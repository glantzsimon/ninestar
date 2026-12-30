(function (window, document) {
    "use strict";
    var script = document.currentScript;
    var path = script && script.getAttribute("data-cookie-path") || "/";
    var analyticsId = script && script.getAttribute("data-analytics-id") || "";
    var name = "NineStarKi.CookieConsent";
    var version = "v1";
    var choice = readChoice();

    function readChoice() {
        var match = document.cookie.split(";").map(function (item) { return item.trim(); })
            .filter(function (item) { return item.indexOf(name + "=") === 0; })[0];
        var value = match ? match.substring(name.length + 1) : "";
        return /^v1\.[0-7]$/.test(value) ? Number(value.split(".")[1]) : null;
    }
    function allows(category) {
        var bit = { analytics: 1, memory: 2, captcha: 4 }[category] || 0;
        return choice !== null && (choice & bit) === bit && bit !== 0;
    }
    function loadAnalytics() {
        if (!allows("analytics") || !analyticsId || !/^[A-Za-z0-9-]+$/.test(analyticsId)) return;
        window.dataLayer = window.dataLayer || [];
        window.gtag = function () { window.dataLayer.push(arguments); };
        window.gtag("js", new Date());
        window.gtag("config", analyticsId, {
            allow_google_signals: false,
            allow_ad_personalization_signals: false,
            cookie_expires: 15552000,
            page_location: window.location.origin + window.location.pathname
        });
        var tag = document.createElement("script");
        tag.async = true;
        tag.src = "https://www.googletagmanager.com/gtag/js?id=" + encodeURIComponent(analyticsId);
        document.head.appendChild(tag);
    }
    function save(analytics, memory, captcha) {
        var next = (analytics ? 1 : 0) | (memory ? 2 : 0) | (captcha ? 4 : 0);
        document.cookie = name + "=" + version + "." + next + "; Path=" + path +
            "; Max-Age=15552000; SameSite=Lax" + (window.location.protocol === "https:" ? "; Secure" : "");
        if (readChoice() !== next) return false;
        if (!memory || !analytics) {
            // Clear only the categories the visitor has withdrawn.
            if (!memory) {
                try {
                    Object.keys(window.localStorage).forEach(function (key) {
                        if (/^NineStarKi\.(CalculatorPerson|CalculatorInputs|TimeZonePrompt)(\.|:)/.test(key)) window.localStorage.removeItem(key);
                    });
                } catch (e) { }
            }
        }
        if (!analytics) clearAnalyticsCookies();
        var previous = choice;
        choice = next;
        if (previous !== next) window.location.reload();
        return true;
    }
    function clearAnalyticsCookies() {
        document.cookie.split(";").forEach(function (item) {
            var cookieName = item.split("=")[0].trim();
            if (!/^(_ga($|_)|_gid$|_gat($|_))/.test(cookieName)) return;
            [path, "/"].forEach(function (cookiePath) {
                document.cookie = cookieName + "=; Max-Age=0; Path=" + cookiePath;
                var host = window.location.hostname.split(".");
                for (var i = 0; i < host.length - 1; i++)
                    document.cookie = cookieName + "=; Max-Age=0; Path=" + cookiePath + "; Domain=." + host.slice(i).join(".");
            });
        });
    }
    window.nineStarCookieConsent = { allows: allows };
    loadAnalytics();

    document.addEventListener("DOMContentLoaded", function () {
        var panel = document.getElementById("cookie-consent");
        if (!panel) return;
        var details = panel.querySelector(".cookie-consent-details");
        var analytics = document.getElementById("cookie-analytics");
        var memory = document.getElementById("cookie-memory");
        var captcha = document.getElementById("cookie-captcha");
        function showPreferences() {
            analytics.checked = allows("analytics");
            memory.checked = allows("memory");
            captcha.checked = allows("captcha");
            details.hidden = false;
            panel.hidden = false;
            analytics.focus();
        }
        function finish(a, m, c) {
            if (save(a, m, c)) panel.hidden = true;
            else panel.querySelector(".cookie-consent-error").hidden = false;
        }
        panel.hidden = choice !== null;
        panel.querySelector(".cookie-accept").addEventListener("click", function () { finish(true, true, true); });
        panel.querySelector(".cookie-reject").addEventListener("click", function () { finish(false, false, false); });
        panel.querySelector(".cookie-manage").addEventListener("click", showPreferences);
        panel.querySelector(".cookie-save").addEventListener("click", function () { finish(analytics.checked, memory.checked, captcha.checked); });
        document.querySelectorAll(".cookie-preferences-open").forEach(function (button) {
            button.addEventListener("click", showPreferences);
        });
    });
})(window, document);
