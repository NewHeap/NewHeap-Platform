import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { provideNhAssistant } from '../../provide-nh-assistant';
import { NhAssistantAnswerAdjustmentRequest } from '../../services/nh-assistant-answer-adjustments';
import { NhAssistantAnswerAdjustmentsComponent } from './nh-assistant-answer-adjustments.component';

async function render(language = 'en'): Promise<ComponentFixture<NhAssistantAnswerAdjustmentsComponent>> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' })
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(language));
  const fixture = TestBed.createComponent(NhAssistantAnswerAdjustmentsComponent);
  fixture.detectChanges();
  return fixture;
}

function buttons(fixture: ComponentFixture<unknown>): HTMLButtonElement[] {
  return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('.adjustments button'));
}

describe('NhAssistantAnswerAdjustmentsComponent', () => {
  it('shows four named buttons in one labelled group and emits the fixed message of the chosen one', async () => {
    const fixture = await render();
    const requests: NhAssistantAnswerAdjustmentRequest[] = [];
    fixture.componentInstance.adjust.subscribe(request => requests.push(request));
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('[role="group"]')?.getAttribute('aria-label')).toBe('Adjust this answer');
    expect(buttons(fixture).map(button => button.textContent?.trim())).toEqual(['Simpler', 'Shorter', 'More detail', 'More technical']);
    expect(buttons(fixture).every(button => button.type === 'button' && !button.disabled)).toBeTrue();

    buttons(fixture)[0].click();
    buttons(fixture)[3].click();

    expect(requests).toEqual([
      { adjustment: 'simpler', text: 'Explain the last answer more simply.' },
      { adjustment: 'more-technical', text: 'Explain the last answer more technically.' }
    ]);
  });

  it('sends the Dutch messages with Dutch labels', async () => {
    const fixture = await render('nl');
    const requests: NhAssistantAnswerAdjustmentRequest[] = [];
    fixture.componentInstance.adjust.subscribe(request => requests.push(request));

    expect(buttons(fixture).map(button => button.textContent?.trim())).toEqual(['Eenvoudiger', 'Korter', 'Meer detail', 'Technischer']);
    buttons(fixture).forEach(button => button.click());

    expect(requests.map(request => request.text)).toEqual([
      'Leg het laatste antwoord eenvoudiger uit.',
      'Geef het laatste antwoord opnieuw, maar korter.',
      'Leg het laatste antwoord uitgebreider uit.',
      'Leg het laatste antwoord technischer uit.'
    ]);
  });

  it('sends nothing while disabled', async () => {
    const fixture = await render();
    const requests: NhAssistantAnswerAdjustmentRequest[] = [];
    fixture.componentInstance.adjust.subscribe(request => requests.push(request));
    fixture.componentRef.setInput('disabled', true);
    fixture.detectChanges();

    expect(buttons(fixture).every(button => button.disabled)).toBeTrue();
    buttons(fixture)[1].click();
    fixture.componentInstance.choose('shorter');

    expect(requests).toEqual([]);
  });

  it('asks once whether to always answer like this, and confirms a stored preference in one line', async () => {
    const fixture = await render();
    const answers: boolean[] = [];
    fixture.componentInstance.offerAnswered.subscribe(answer => answers.push(answer));
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('.offer')).toBeNull();

    fixture.componentRef.setInput('offer', { adjustment: 'simpler', state: 'offered' });
    fixture.detectChanges();

    const offer = element.querySelector('.offer') as HTMLElement;
    expect(offer.getAttribute('role')).toBe('group');
    expect(element.querySelector(`#${offer.getAttribute('aria-labelledby')}`)?.textContent).toContain('Always answer like this?');
    expect(offer.querySelector('.what')?.textContent).toBe('Simpler');
    const yes = offer.querySelector('[data-offer="yes"]') as HTMLButtonElement;
    const no = offer.querySelector('[data-offer="no"]') as HTMLButtonElement;
    expect([yes.textContent?.trim(), no.textContent?.trim()]).toEqual(['Yes', 'No']);
    yes.focus();
    yes.click();
    expect(answers).toEqual([true]);

    fixture.componentRef.setInput('offer', { adjustment: 'simpler', state: 'saving' });
    fixture.detectChanges();
    expect((element.querySelector('[data-offer="yes"]') as HTMLButtonElement).disabled).toBeTrue();
    expect(element.querySelector('.offer')?.getAttribute('aria-busy')).toBe('true');

    fixture.componentRef.setInput('offer', { adjustment: 'simpler', state: 'saved' });
    fixture.detectChanges();
    await fixture.whenStable();

    const confirmation = element.querySelector('.confirmation') as HTMLElement;
    expect(element.querySelector('.offer')).toBeNull();
    expect(confirmation.getAttribute('role')).toBe('status');
    expect(confirmation.textContent).toContain('Saved. The assistant answers like this from now on.');
    expect(document.activeElement).withContext('focus stays with the confirmation').toBe(confirmation);
    (confirmation.querySelector('button[aria-label="Close this message"]') as HTMLButtonElement).click();
    expect(answers).toEqual([true, false]);
  });

  it('says when the preference could not be stored and offers again', async () => {
    const fixture = await render('nl');
    const answers: boolean[] = [];
    fixture.componentInstance.offerAnswered.subscribe(answer => answers.push(answer));
    fixture.componentRef.setInput('offer', { adjustment: 'shorter', state: 'failed' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('.question')?.textContent).toContain('Altijd zo antwoorden?');
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Je voorkeur kon niet worden opgeslagen.');
    (element.querySelector('[data-offer="no"]') as HTMLButtonElement).click();

    expect(answers).toEqual([false]);
  });
});
