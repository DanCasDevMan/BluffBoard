import { Component, computed, inject, input, linkedSignal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameService } from '../game/game.service';
import { MAX_LIE_LENGTH, RoomView } from '../game/models';
import { Scoreboard } from './scoreboard';

@Component({
  selector: 'app-writing',
  imports: [FormsModule, Scoreboard],
  template: `
    @if (view().myLie && !editing()) {
      <section class="card stack center">
        <p class="muted">Your lie</p>
        <p class="lie">"{{ view().myLie }}"</p>
        <button class="link" (click)="editing.set(true)">Change it</button>
      </section>
      <section class="card">
        <h2>Waiting for {{ waitingFor() }} more…</h2>
        <app-scoreboard [players]="view().players" [meId]="view().meId" [ranked]="false" [showDone]="true" />
      </section>
    } @else {
      <section class="card stack">
        <p class="muted">Write a fake answer that sounds real. If it's the actual answer, you'll be asked to try again.</p>
        <textarea
          [(ngModel)]="text"
          [maxlength]="maxLength"
          rows="2"
          placeholder="Your lie…"
          autofocus
          (keydown.enter)="$event.preventDefault(); submit()"
        ></textarea>
        <div class="split">
          <small class="muted">{{ text.length }}/{{ maxLength }}</small>
          <button class="primary" [disabled]="!text.trim()" (click)="submit()">Submit lie</button>
        </div>
      </section>
    }
  `,
})
export class Writing {
  private readonly game = inject(GameService);
  readonly view = input.required<RoomView>();

  protected readonly maxLength = MAX_LIE_LENGTH;
  /** Resets to "not editing" whenever a new prompt arrives. */
  protected readonly editing = linkedSignal({ source: () => this.view().round, computation: () => false });
  protected readonly waitingFor = computed(() => this.view().players.filter((p) => p.connected && !p.done).length);
  protected text = '';

  protected async submit() {
    if (!this.text.trim()) return;
    try {
      await this.game.submitLie(this.text);
      this.editing.set(false);
    } catch {
      // The toast says why (usually: too close to the truth). Keep the text so they can tweak it.
    }
  }
}
