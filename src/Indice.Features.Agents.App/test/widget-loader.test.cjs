const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '..', 'public', 'widget.js'), 'utf8');

/**
 * Runs the loader on a page whose script tag has `dataset`, and opens the chat.
 * `storage` is the page's session storage (pass the same Map again for the next page of the site); `phone` makes the
 * page as narrow as a phone.
 */
function loadWidget(dataset, { storage = new Map(), phone = false } = {}) {
  class Element {
    constructor() {
      this.classList = { add() {}, toggle() {} };
      this.attributes = {};
    }
    setAttribute(name, value) {
      this.attributes[name] = value;
    }
    toggleAttribute() {}
    addEventListener() {}
    focus() {}
    appendChild(child) {
      if (child.tagName === 'iframe') this.frame = child;
      if (child.tagName === 'img') this.image = child;
    }
  }
  class HTMLScriptElement extends Element {
    constructor() {
      super();
      this.src = 'https://dex.test/chat/widget.js';
      this.dataset = dataset;
    }
  }
  const panel = new Element();
  const launcher = new Element();
  const face = new Element();
  const root = {
    querySelector(selector) {
      return { '.panel': panel, '.launcher': launcher, '.face': face }[selector];
    },
    addEventListener() {},
  };
  const host = new Element();
  host.attachShadow = () => root;
  /** What the loader posted to the frame, oldest first. */
  const posted = [];
  const document = {
    currentScript: new HTMLScriptElement(),
    body: new Element(),
    createElement(tagName) {
      if (tagName === 'div') return host;
      const element = new Element();
      element.tagName = tagName;
      if (tagName === 'iframe') {
        // Copied out of the loader's realm, so they compare equal to plain objects here.
        element.contentWindow = { postMessage: (message) => posted.push(JSON.parse(JSON.stringify(message))) };
      }
      return element;
    },
  };
  const listeners = {};
  const window = {
    location: { href: 'https://example.test/page' },
    addEventListener(type, listener) {
      listeners[type] = listener;
    },
    dispatchEvent() {},
    matchMedia: () => ({ matches: phone, addEventListener() {} }),
  };
  window.top = window.self = window;
  const sessionStorage = {
    getItem: (key) => (storage.has(key) ? storage.get(key) : null),
    setItem: (key, value) => storage.set(key, String(value)),
    removeItem: (key) => storage.delete(key),
  };
  vm.runInNewContext(source, { window, document, sessionStorage, HTMLScriptElement, URL, URLSearchParams, CustomEvent: class {} });
  window.DexWidget.open();
  return {
    url: new URL(panel.frame.src),
    launcherLogo: face.image.src,
    posted,
    /** How the page lays the chat out: `drawer` or `panel`. */
    display: () => host.attributes['data-display'],
    /** Delivers a message from the chat frame to the page. */
    receive: (data) => listeners.message({ source: panel.frame.contentWindow, origin: 'https://dex.test', data }),
  };
}

test('opens the chat as a drawer unless the page asks for the panel', () => {
  assert.equal(loadWidget({}).display(), 'drawer');
  assert.equal(loadWidget({ display: 'panel' }).display(), 'panel');
  assert.equal(loadWidget({ display: ' Drawer ' }).display(), 'drawer');
  assert.equal(loadWidget({ display: 'sideways' }).display(), 'drawer');
});

test('switches layout when the chat header asks, tells the frame, and keeps the choice on the next page', () => {
  const storage = new Map();
  const widget = loadWidget({}, { storage });
  const display = (mode) => ({ dexWidget: 1, type: 'display', payload: { mode, resizable: true } });

  assert.equal(widget.posted.length, 0, 'nothing is posted before the frame is ready');
  widget.receive({ dexWidget: 1, type: 'ready' });
  assert.deepEqual(widget.posted.at(-1), display('drawer'));

  widget.receive({ dexWidget: 1, type: 'display', payload: 'panel' });
  assert.equal(widget.display(), 'panel');
  assert.deepEqual(widget.posted.at(-1), display('panel'));

  widget.receive({ dexWidget: 1, type: 'display', payload: 'sideways' });
  assert.equal(widget.display(), 'panel', 'an unknown layout is ignored');

  assert.equal(loadWidget({ display: 'drawer' }, { storage }).display(), 'panel', 'the choice outlives the page');
});

test('tells the frame there is nothing to switch on a phone, where both layouts fill the screen', () => {
  const widget = loadWidget({}, { phone: true });
  widget.receive({ dexWidget: 1, type: 'ready' });
  assert.deepEqual(widget.posted.at(-1), { dexWidget: 1, type: 'display', payload: { mode: 'drawer', resizable: false } });
});

test('puts the idle Dex mark on the launcher, or the logo of the theme it was given', () => {
  assert.equal(loadWidget({}).launcherLogo, 'https://dex.test/chat/dex-logo.svg#blink');
  assert.equal(loadWidget({ theme: 'acme' }).launcherLogo, 'https://dex.test/chat/acme-logo.svg');
});

test('passes the configured language to the widget iframe without disturbing other options', () => {
  const { url } = loadWidget({ language: ' EL ', theme: 'acme', refid: 'car 123', category: 'Service/FAQ' });
  assert.equal(url.origin + url.pathname, 'https://dex.test/chat/embed');
  assert.equal(url.searchParams.get('uilang'), 'EL');
  assert.equal(url.searchParams.get('uitheme'), 'acme');
  assert.equal(url.searchParams.get('refid'), 'car 123');
  assert.equal(url.searchParams.get('category'), 'Service/FAQ');
});

test('leaves language selection unchanged when the attribute is absent or blank', () => {
  for (const language of [undefined, '   ']) {
    const { url } = loadWidget({ language });
    assert.equal(url.searchParams.has('uilang'), false);
    assert.equal(url.searchParams.get('category'), '');
  }
});

test('encodes an invalid language as a single parameter for the embed to validate', () => {
  const { url } = loadWidget({ language: 'el&uitheme=other' });
  assert.equal(url.searchParams.get('uilang'), 'el&uitheme=other');
  assert.equal(url.searchParams.has('uitheme'), false);
});
