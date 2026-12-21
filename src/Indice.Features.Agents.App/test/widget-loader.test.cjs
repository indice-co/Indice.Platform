const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname, '..', 'public', 'widget.js'), 'utf8');

function loadWidget(dataset) {
  class Element {
    constructor() {
      this.classList = { add() {}, toggle() {} };
    }
    setAttribute() {}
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
  const document = {
    currentScript: new HTMLScriptElement(),
    body: new Element(),
    createElement(tagName) {
      if (tagName === 'div') return host;
      const element = new Element();
      element.tagName = tagName;
      return element;
    },
  };
  const window = {
    location: { href: 'https://example.test/page' },
    addEventListener() {},
    dispatchEvent() {},
  };
  window.top = window.self = window;
  const sessionStorage = { getItem() { return null; }, setItem() {}, removeItem() {} };
  vm.runInNewContext(source, { window, document, sessionStorage, HTMLScriptElement, URL, URLSearchParams, CustomEvent: class {} });
  window.DexWidget.open();
  return { url: new URL(panel.frame.src), launcherLogo: face.image.src };
}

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
