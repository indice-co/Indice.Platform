import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideMarkdown } from 'ngx-markdown';

import { ChatMessageContent, ChatMessagePart } from '../../core/services/dex-api.service';
import { ChatThreadComponent } from './chat-thread.component';
import { ThreadMessage } from './chat.models';
import { pinColourScheme } from '../../../testing/colour-testing';
import { provideTranslateTesting } from '../../../testing/translate-testing';
import {
  HITL_REQUEST_MEDIA_TYPE,
  HITL_RESPONSE_MEDIA_TYPE,
  MULTIPLE_CHOICE_MEDIA_TYPE,
} from './parts/part-contracts';

const CHOICE_VALUE = '{"options":["Tell me about faq"]}';

const HITL_REQUEST_VALUE = '{"Text":null,"RequestId":"a1b2","Properties":{}}';

describe('ChatThreadComponent', () => {
  let fixture: ComponentFixture<ChatThreadComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ChatThreadComponent],
      providers: [provideZonelessChangeDetection(), provideMarkdown(), provideTranslateTesting()],
    }).compileComponents();
    fixture = TestBed.createComponent(ChatThreadComponent);
  });

  function render(messages: ThreadMessage[]): HTMLElement {
    fixture.componentRef.setInput('messages', messages);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('stacks each part as its own block instead of welding them into one bubble', () => {
    const host = render([
      assistant([
        part('text/markdown', 'Here is what I found.'),
        part(MULTIPLE_CHOICE_MEDIA_TYPE, CHOICE_VALUE),
        part('text/markdown', 'Anything else?'),
      ]),
    ]);

    const stack = host.querySelector('.flex.flex-col.gap-3');
    expect(stack).toBeTruthy();
    expect(stack!.querySelectorAll('app-chat-message-part').length).toBe(3);
    // The choice part separates the two prose blocks.
    expect(stack!.querySelectorAll('.markdown').length).toBe(2);
  });

  it('shows both text blocks without speech bubble tails', () => {
    const host = render([
      assistant([part('text/markdown', 'First.'), part('text/markdown', 'Second.')]),
    ]);

    const bubbles = Array.from(host.querySelectorAll('.markdown'));
    expect(bubbles.length).toBe(2);
    expect(bubbles[0].classList).not.toContain('rounded-tl-sm');
    expect(bubbles[1].classList).not.toContain('rounded-tl-sm');
  });

  it('aligns feedback with the reply and usage with the opposite edge', () => {
    fixture.componentRef.setInput('questionsTotal', 10);
    const host = render([{ ...assistant([part('text/markdown', 'Answer')]), messageId: 'answer' }]);
    const good = host.querySelector<HTMLButtonElement>('[aria-label="Good answer"]')!;
    const bad = host.querySelector<HTMLButtonElement>('[aria-label="Bad answer"]')!;
    const usage = host.querySelector('[title="Questions used in this conversation"]')!;
    expect(usage.textContent).toContain('1/10');
    for (const width of [320, 1024]) {
      host.style.cssText = `display:block;width:${width}px`;
      const text = host.querySelector('.markdown')!.getBoundingClientRect();
      const icon = good.querySelector('svg')!.getBoundingClientRect();
      const count = usage.getBoundingClientRect();
      expect(icon.left).toBeCloseTo(text.left, 0);
      expect(icon.top).toBeGreaterThanOrEqual(text.bottom);
      expect(count.right).toBeCloseTo(text.right, 0);
      expect(count.top + count.height / 2).toBeCloseTo(icon.top + icon.height / 2, 0);
      expect(bad.getBoundingClientRect().right).toBeLessThan(count.left);
    }
    const changed = jasmine.createSpy('changed');
    fixture.componentInstance.likeChanged.subscribe(changed);
    good.click();
    bad.click();
    expect(changed.calls.allArgs()).toEqual([[{ messageId: 'answer', like: true }], [{ messageId: 'answer', like: false }]]);
  });

  for (const liked of [true, false]) {
    it(`fills the selected ${liked ? 'up' : 'down'} thumb without a halo and allows undo`, () => {
      const host = render([{ ...assistant([part('text/markdown', 'Answer')]), messageId: 'answer', liked }]);
      const selected = host.querySelector<HTMLButtonElement>('[feedback] button[aria-pressed="true"]')!;
      const other = host.querySelector('[feedback] button[aria-pressed="false"]')!;
      expect(selected.getAttribute('aria-label')).toBe(liked ? 'Good answer' : 'Bad answer');
      const style = getComputedStyle(selected);
      expect(style.backgroundColor).toBe('rgba(0, 0, 0, 0)');
      expect(style.boxShadow).toBe('none');
      expect(getComputedStyle(selected.querySelector('path')!).fill).toBe(style.color);
      expect(getComputedStyle(other.querySelector('path')!).fill).toBe('none');
      const changed = jasmine.createSpy('changed');
      fixture.componentInstance.likeChanged.subscribe(changed);
      selected.click();
      expect(changed).toHaveBeenCalledWith({ messageId: 'answer', like: null });
    });
  }

  it('shows feedback without hover and keeps long source headings readable', () => {
    const heading = 'Πώς μπορώ να αλλάξω τον λογαριασμό μου;';
    const host = render([{
      ...assistant([part('text/markdown', 'Answer')]),
      messageId: 'answer',
      citations: [
        { number: 14, headingPath: `IRIS Payments > Συχνές ερωτήσεις > ${heading}`, sourceUrl: '/help' },
        { number: 21, title: 'IRIS Payments', headingPath: 'IRIS Payments > Ενεργοποίηση' },
        { number: 25, title: 'Reference' },
      ],
    }]);
    expect(getComputedStyle(host.querySelector('[feedback]')!).opacity).toBe('1');
    const toggle = host.querySelector<HTMLButtonElement>('[aria-label="Toggle sources"]')!;
    toggle.click();
    fixture.detectChanges();
    const rows = host.querySelectorAll<HTMLElement>('ul[aria-label="Sources"] li');
    expect(rows.length).toBe(3);
    const link = rows[0].querySelector('a')!;
    expect(link.getAttribute('href')).toBe('/help');
    expect(link.textContent).toContain(heading);
    expect(rows[0].querySelector('p')?.textContent).toContain('IRIS Payments › Συχνές ερωτήσεις');
    expect(rows[1].querySelector('a')).toBeNull();
    expect(rows[1].textContent).toContain('Ενεργοποίηση');
    expect(rows[2].textContent).toContain('Reference');
    const badge = rows[0].querySelector('span')!;
    expect(badge.textContent?.trim()).toBe('14');
    for (const width of [320, 1024]) {
      host.style.cssText = `display:block;width:${width}px`;
      expect(badge.offsetHeight).toBeLessThanOrEqual(24);
      expect(rows[0].scrollWidth).toBeLessThanOrEqual(rows[0].clientWidth);
      expect(link.getBoundingClientRect().bottom).toBeLessThanOrEqual(rows[0].getBoundingClientRect().bottom);
      if (width === 320) expect(link.getClientRects().length).toBeGreaterThan(1);
    }
    toggle.click();
    fixture.detectChanges();
    expect(host.querySelector('ul[aria-label="Sources"]')).toBeNull();
  });

  it('shows the still mark beside a finished reply and the thinking mark beside the one being written', () => {
    fixture.componentRef.setInput('streaming', true);
    const host = render([assistant([part('text/markdown', 'Done.')])]);

    const marks = Array.from(host.querySelectorAll('img')).map((mark) => mark.getAttribute('src'));
    expect(marks).toEqual(['dex-logo.svg', 'dex-logo.svg?thinking#thinking']);
  });

  it('colours the progress dots of the step chip with the accent', () => {
    fixture.componentRef.setInput('streaming', true);
    fixture.componentRef.setInput('step', 'chat.working');
    const host = render([]);

    expect(host.textContent).toContain('Working…');
    const dots = host.querySelector('.loading')!;
    const unpin = pinColourScheme('light');
    try {
      expect(getComputedStyle(dots).color).toBe('rgb(74, 104, 0)');
      pinColourScheme('dark');
      expect(getComputedStyle(dots).color).withContext('on the dark page').toBe('rgb(200, 240, 49)');
    } finally {
      unpin();
    }
  });

  it('leaves no element in the stack for a part it cannot render', () => {
    const host = render([
      assistant([
        part('text/markdown', 'Here is what I found.'),
        part('application/vnd.indice.not-invented-yet+json', '{"a":1}'),
      ]),
    ]);

    const hosts = Array.from(host.querySelectorAll('app-chat-message-part'));
    expect(hosts.length).toBe(2);
    // The host is display:contents, so an empty one occupies no row and eats no gap.
    expect(hosts[1].children.length).toBe(0);
  });

  it('keeps interactive parts live only on the last message of the thread', () => {
    const host = render([
      assistant([part(MULTIPLE_CHOICE_MEDIA_TYPE, CHOICE_VALUE)]),
      user('Tell me about faq'),
      assistant([part(MULTIPLE_CHOICE_MEDIA_TYPE, CHOICE_VALUE)]),
    ]);

    const optionButtons = Array.from(host.querySelectorAll<HTMLButtonElement>('app-chat-options button'));
    expect(optionButtons.length).toBe(2);
    expect(optionButtons[0].disabled).toBeTrue(); // answered — it is no longer last
    expect(optionButtons[1].disabled).toBeFalse();
  });

  it('prints only the text of a user turn that also carries a structured answer', () => {
    // The HITL answer's value is a data URI; before the bubble filtered its parts it spilled straight into the thread,
    // both on send and again on every reload of the conversation.
    const host = render([
      {
        role: 'User',
        content: new ChatMessageContent({
          parts: [
            part('text/plain', 'EL123456789'),
            part(HITL_RESPONSE_MEDIA_TYPE, `data:${HITL_RESPONSE_MEDIA_TYPE};base64,eyJ0ZXh0IjoiRUwxMjM0NTY3ODkifQ==`),
          ],
        }),
      },
    ]);

    expect(host.textContent).toContain('EL123456789');
    expect(host.textContent).not.toContain('base64');
  });

  it('keeps a hitl request answerable only on the last message of the thread', () => {
    const host = render([
      assistant([part(HITL_REQUEST_MEDIA_TYPE, HITL_REQUEST_VALUE)]),
      user('EL123456789'),
      assistant([part(HITL_REQUEST_MEDIA_TYPE, HITL_REQUEST_VALUE)]),
    ]);

    const fields = Array.from(host.querySelectorAll<HTMLInputElement>('app-chat-hitl input'));
    expect(fields.length).toBe(2);
    expect(fields[0].disabled).toBeTrue(); // answered — it is no longer last
    expect(fields[1].disabled).toBeFalse();
  });

  it('re-emits what an interactive part was picked, for the page to send', () => {
    const picked: string[] = [];
    fixture.componentInstance.pick.subscribe((text) => picked.push(text));
    const host = render([assistant([part(MULTIPLE_CHOICE_MEDIA_TYPE, CHOICE_VALUE)])]);

    host.querySelector<HTMLButtonElement>('app-chat-options button')!.click();

    expect(picked).toEqual(['Tell me about faq']);
  });
});

function part(contentType: string, value: string): ChatMessagePart {
  return new ChatMessagePart({ contentType, value });
}

function assistant(parts: ChatMessagePart[]): ThreadMessage {
  return { role: 'Assistant', content: new ChatMessageContent({ parts }) };
}

function user(text: string): ThreadMessage {
  return { role: 'User', content: new ChatMessageContent({ parts: [part('text/markdown', text)] }) };
}
