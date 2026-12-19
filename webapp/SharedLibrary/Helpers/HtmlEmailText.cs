using HtmlAgilityPack;
using System;
using System.Text;
using System.Text.RegularExpressions;

namespace K9.SharedLibrary.Helpers
{
    public static class HtmlEmailText
    {
        public static string ToPlainText(string html)
        {
            if (string.IsNullOrEmpty(html))
                return string.Empty;

            var document = new HtmlDocument();
            document.LoadHtml(html);
            var text = new StringBuilder();
            AppendNode(document.DocumentNode, text, 0);

            var result = Regex.Replace(text.ToString(), @"[ \t]+", " ");
            result = Regex.Replace(result, @" *\n *", "\n");
            return Regex.Replace(result, @"\n{3,}", "\n\n").Trim();
        }

        private static void AppendNode(HtmlNode node, StringBuilder text, int depth)
        {
            if (depth > 128)
                throw new FormatException("HTML email nesting exceeds the plain-text conversion limit.");

            if (node.NodeType == HtmlNodeType.Comment)
                return;

            if (node.NodeType == HtmlNodeType.Text)
            {
                text.Append(Regex.Replace(HtmlEntity.DeEntitize(node.InnerText), @"\s+", " "));
                return;
            }

            var name = node.Name.ToLowerInvariant();
            switch (name)
            {
                case "head":
                case "script":
                case "style":
                case "title":
                case "template":
                case "noscript":
                    return;
                case "br":
                    text.Append('\n');
                    return;
                case "img":
                    var alt = HtmlEntity.DeEntitize(node.GetAttributeValue("alt", ""));
                    if (!string.IsNullOrWhiteSpace(alt))
                        text.Append(alt);
                    return;
                case "li":
                    text.Append("\n- ");
                    break;
                case "p":
                case "div":
                case "section":
                case "h1":
                case "h2":
                case "h3":
                case "h4":
                case "h5":
                case "h6":
                case "blockquote":
                case "tr":
                    text.Append('\n');
                    break;
            }

            foreach (var child in node.ChildNodes)
                AppendNode(child, text, depth + 1);

            if (name == "a")
            {
                var href = HtmlEntity.DeEntitize(node.GetAttributeValue("href", "")).Trim();
                if (Uri.TryCreate(href, UriKind.Absolute, out var uri) &&
                    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto) &&
                    !string.Equals(HtmlEntity.DeEntitize(node.InnerText).Trim(), href, StringComparison.Ordinal))
                {
                    text.Append(" (").Append(href).Append(")");
                }
            }
            else if (name == "td" || name == "th")
                text.Append(' ');
            else if (name == "li" || name == "tr" || name == "div" || name == "section" || name == "blockquote" ||
                     name == "p" || (name.Length == 2 && name[0] == 'h' && name[1] >= '1' && name[1] <= '6'))
                text.Append('\n');
        }
    }
}
