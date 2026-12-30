// Offline checks for the website consent flow.
const assert = require('assert');
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const source = fs.readFileSync(path.join(__dirname, '../../webapp/WebApplication/Scripts/k9/cookieConsent.js'), 'utf8');

function run(initial) {
    const cookies = new Map(initial ? [['NineStarKi.CookieConsent', initial]] : []);
    const storage = { 'NineStarKi.CalculatorPerson.v1': '{}', 'NineStarKi.CalculatorInputs.v1:x': '{}',
        'NineStarKi.TimeZonePrompt.v1:x': 'dismissed', unrelated: 'keep' };
    Object.defineProperty(storage, 'removeItem', { value: key => { delete storage[key]; } });
    const elements = {};
    function element() {
        return { hidden: true, checked: false, events: {}, focus() {},
            addEventListener(name, fn) { this.events[name] = fn; },
            querySelector(selector) { return get(selector); } };
    }
    function get(id) { return elements[id] || (elements[id] = element()); }
    const scripts = [];
    let ready, reloads = 0;
    const document = {
        currentScript: { getAttribute: key => key === 'data-cookie-path' ? '/' : 'G-TEST' },
        get cookie() { return Array.from(cookies, ([k,v]) => k + '=' + v).join('; '); },
        set cookie(value) {
            const parts = value.split(';'), pair = parts[0].split('=');
            if (parts.some(p => p.trim() === 'Max-Age=0')) cookies.delete(pair[0]);
            else cookies.set(pair[0], pair[1]);
        },
        addEventListener(name, fn) { ready = fn; },
        getElementById: get,
        querySelectorAll() { return [get('footer')]; },
        createElement() { return {}; },
        head: { appendChild(tag) { scripts.push(tag); } }
    };
    const window = { localStorage: storage, location: { protocol: 'https:', hostname: 'example.com',
        origin: 'https://example.com', pathname: '/test', reload() { reloads++; } } };
    vm.runInNewContext(source, { window, document, Date });
    ready();
    return { cookies, storage, scripts, window, get, reloads: () => reloads,
        click: id => get(id).events.click() };
}
let x = run();
assert.equal(x.scripts.length, 0);
assert.equal(x.get('cookie-consent').hidden, false);
assert.equal(x.window.nineStarCookieConsent.allows('memory'), false);
x.click('.cookie-reject');
assert.equal(x.cookies.get('NineStarKi.CookieConsent'), 'v1.0');
assert.equal(x.reloads(), 1);
assert.equal(x.storage.unrelated, 'keep');
assert.equal(x.storage['NineStarKi.TimeZonePrompt.v1:x'], undefined);
x = run('v1.0');
assert.equal(x.get('cookie-consent').hidden, true);
x.click('footer');
x.get('cookie-analytics').checked = true;
x.click('.cookie-save');
assert.equal(x.cookies.get('NineStarKi.CookieConsent'), 'v1.1');
x = run('v1.1');
assert.equal(x.scripts.length, 1);
assert.equal(x.window.nineStarCookieConsent.allows('captcha'), false);
assert.equal(x.window.nineStarCookieConsent.allows('memory'), false);
x.cookies.set('_ga', 'test');
x.click('footer');
x.click('.cookie-reject');
assert.equal(x.cookies.has('_ga'), false);
assert.equal(x.cookies.get('NineStarKi.CookieConsent'), 'v1.0');
x = run('v1.7');
assert.equal(x.window.nineStarCookieConsent.allows('memory'), true);
assert.equal(x.window.nineStarCookieConsent.allows('captcha'), false);
x = run('v0.7');
assert.equal(x.scripts.length, 0);
assert.equal(x.get('cookie-consent').hidden, false);
x.click('.cookie-accept');
assert.equal(x.cookies.get('NineStarKi.CookieConsent'), 'v1.3');
console.log('Cookie consent checks passed');
