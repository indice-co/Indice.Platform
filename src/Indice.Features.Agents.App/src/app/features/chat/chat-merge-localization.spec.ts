import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';

import greek from '../../../../../Indice.Features.Agents.Server/Resources/Agents.Ui.TranslationApi.el.resx';
import { provideTranslateTesting } from '../../../testing/translate-testing';
import { ChatCitationsComponent } from './chat-citations.component';
import { ChatComposerComponent } from './chat-composer.component';
import { ChatHitlComponent } from './parts/chat-hitl.component';

function greekValue(key: string): string {
  const doc = new DOMParser().parseFromString(greek, 'application/xml');
  const value = Array.from(doc.querySelectorAll('root > data'))
    .find((entry) => entry.getAttribute('name') === key)?.querySelector('value')?.textContent;
  if (!value) {
    throw new Error(`Missing Greek translation: ${key}`);
  }
  return value;
}

describe('Redesigned chat localization', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ChatCitationsComponent, ChatComposerComponent, ChatHitlComponent],
      providers: [provideZonelessChangeDetection(), provideTranslateTesting()],
    }).compileComponents();
  });

  function switchToGreek(): void {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('el', {
      composer: {
        placeholder: greekValue('composer.placeholder'),
        messageLabel: greekValue('composer.messageLabel'),
        hint: greekValue('composer.hint'),
        send: greekValue('composer.send'),
        sendMessage: greekValue('composer.sendMessage'),
      },
      citations: {
        countOne: greekValue('citations.countOne'),
        source: greekValue('citations.source'),
        sources: greekValue('citations.sources'),
        toggle: greekValue('citations.toggle'),
      },
      hitl: {
        yourAnswer: greekValue('hitl.yourAnswer'),
        sendAnswer: greekValue('hitl.sendAnswer'),
      },
    });
    translate.use('el');
  }

  it('updates the surviving composer input and hint when the language changes', async () => {
    const fixture = TestBed.createComponent(ChatComposerComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const input = el.querySelector('textarea')!;
    expect(el.querySelectorAll('textarea').length).toBe(1);
    expect(input.placeholder).toContain('Ask');

    switchToGreek();
    await fixture.whenStable();
    expect(input.placeholder).toContain('Ρωτήστε');
    expect(input.getAttribute('aria-label')).toContain('Μήνυμα');
    expect(el.textContent).toContain(greekValue('composer.hint'));
  });

  it('localizes a missing source heading in the redesigned source list', async () => {
    const fixture = TestBed.createComponent(ChatCitationsComponent);
    fixture.componentRef.setInput('citations', [{}]);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    el.querySelector<HTMLButtonElement>('button')!.click();
    await fixture.whenStable();
    expect(el.querySelector('li')!.textContent).toContain('Source');

    switchToGreek();
    await fixture.whenStable();
    expect(el.querySelector('ul')!.getAttribute('aria-label')).toBe(greekValue('citations.sources'));
    expect(el.querySelector('li')!.textContent).toContain(greekValue('citations.source'));
  });

  it('localizes the answer control and still submits only once', async () => {
    const fixture = TestBed.createComponent(ChatHitlComponent);
    fixture.componentRef.setInput('request', {});
    await fixture.whenStable();
    switchToGreek();
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('label')!.textContent).toContain(greekValue('hitl.yourAnswer'));
    const button = el.querySelector<HTMLButtonElement>('button')!;
    expect(button.getAttribute('aria-label')).toBe(greekValue('hitl.sendAnswer'));
    const answers: string[] = [];
    fixture.componentInstance.pick.subscribe((answer) => answers.push(answer));
    const input = el.querySelector('input')!;
    input.value = 'Answer';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    button.click();
    button.click();
    await fixture.whenStable();
    expect(answers).toEqual(['Answer']);
  });
});
