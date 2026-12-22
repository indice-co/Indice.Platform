import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { BrandMarkComponent } from './brand-mark.component';

const root = document.documentElement;

/** Sets or clears the theme's adorner on <html> and touches `data-theme`, as a theme change does, so brand.ts re-reads it. */
async function setAdorner(image: string | null): Promise<void> {
  if (image === null) {
    root.style.removeProperty('--app-logo-adorner');
  } else {
    root.style.setProperty('--app-logo-adorner', image);
  }
  root.setAttribute('data-theme', root.getAttribute('data-theme') || 'dex');
  await Promise.resolve();
}

describe('BrandMarkComponent', () => {
  let fixture: ComponentFixture<BrandMarkComponent>;
  let host: HTMLElement;

  const images = () => Array.from(host.querySelectorAll('img'));
  const box = (element: Element) => {
    const rect = element.getBoundingClientRect();
    return [rect.left, rect.top, rect.width, rect.height];
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [BrandMarkComponent],
      providers: [provideZonelessChangeDetection()],
    }).compileComponents();
    fixture = TestBed.createComponent(BrandMarkComponent);
    host = fixture.nativeElement as HTMLElement;
    // Sized by its host, as the chat does with `size-8`, and away from the page's edges so an adorner has room.
    host.style.cssText = 'width:32px;height:32px;margin:40px';
    await fixture.whenStable();
  });

  afterEach(() => setAdorner(null));

  it('shows the image of the state it is asked for, filling its host', async () => {
    expect(images().map((image) => image.getAttribute('src'))).toEqual(['dex-logo.svg']);
    expect(box(images()[0])).toEqual(box(host));

    fixture.componentRef.setInput('state', 'idle');
    fixture.componentRef.setInput('alt', 'Dex');
    await fixture.whenStable();
    expect(images()[0].getAttribute('src')).toBe('dex-logo.svg?blink#blink');
    expect(images()[0].getAttribute('alt')).toBe('Dex');

    fixture.componentRef.setInput('state', 'thinking');
    await fixture.whenStable();
    expect(images()[0].getAttribute('src')).toBe('dex-logo.svg?thinking#thinking');
  });

  it('lays the theme adorner over the mark without moving or resizing it', async () => {
    const before = box(images()[0]);

    await setAdorner('adorner-santa-hat.svg');
    await fixture.whenStable();

    const [mark, adorner] = images();
    expect(box(mark)).withContext('the mark stays where it was').toEqual(before);
    expect(box(host)).withContext('and so does its host').toEqual(before);
    // A canvas twice the mark, centred on it: half a mark of room on every side.
    expect(box(adorner)).toEqual([before[0] - 16, before[1] - 16, 64, 64]);
    expect(adorner.getAttribute('src')).toBe('adorner-santa-hat.svg');
    // The hat that ships with the app is a real image the browser can draw, on a square canvas.
    await adorner.decode();
    expect(adorner.naturalWidth).toBeGreaterThan(0);
    expect(adorner.naturalWidth).toBe(adorner.naturalHeight);
    expect(images().length).withContext('and it stays once loaded').toBe(2);
    expect(getComputedStyle(adorner).pointerEvents).withContext('clicks pass through').toBe('none');
    expect([adorner.getAttribute('alt'), adorner.getAttribute('aria-hidden')]).withContext('decoration').toEqual(['', 'true']);

    await setAdorner(null);
    await fixture.whenStable();
    expect(images().length).withContext('a theme without one').toBe(1);
  });

  it('leaves out an adorner that cannot be loaded', async () => {
    await setAdorner('no-such-adorner.svg');
    await fixture.whenStable();
    expect(images().length).toBe(2);

    images()[1].dispatchEvent(new Event('error'));
    await fixture.whenStable();
    expect(images().map((image) => image.getAttribute('src'))).toEqual(['dex-logo.svg']);
  });
});
