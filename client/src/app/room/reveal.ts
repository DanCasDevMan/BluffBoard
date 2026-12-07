import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { GameService } from '../game/game.service';
import { RoomView } from '../game/models';
import { Scoreboard } from './scoreboard';

/** Must match Room.RevealStepTime and Room.RevealScoresTime on the server. */
const STEP_MS = 4000;
const SCORES_MS = 10000;

/** Shows the answers one at a time (who fell for it, then who wrote it), the truth last, then the scores. */
@Component({
  selector: 'app-reveal',
  imports: [Scoreboard],
  template: `
    @if (current(); as item) {
      <section class="card reveal" [class.truth]="item.isTruth && unmasked()" [class.lie]="!item.isTruth && unmasked()">
        <p class="reveal-text">"{{ item.text }}"</p>

        @if (item.voters.length) {
          <p class="muted">Picked by {{ item.voters.join(', ') }}</p>
        } @else {
          <p class="muted">Nobody picked it.</p>
        }

        @if (unmasked()) {
          @if (item.isTruth) {
            <p class="verdict">✅ THE TRUTH!</p>
            @if (item.voters.length) {
              <p>+{{ item.points }} each for finding it</p>
            }
          } @else {
            <p class="verdict">🤥 A lie by {{ item.authors.join(' & ') }}</p>
            <p>+{{ item.points }} for fooling {{ item.voters.length }}</p>
          }
        }
      </section>
      <p class="muted center">{{ step() + 1 }} / {{ items().length }}</p>
    } @else {
      <section class="card">
        <h2>Scores after round {{ view().round }}</h2>
        <app-scoreboard [players]="view().players" [meId]="view().meId" [showGains]="true" />
      </section>
    }

    @if (view().isHost) {
      <button class="secondary" (click)="game.next()">
        {{ view().round === view().totalRounds ? 'See final results' : 'Next round' }} →
      </button>
    }
  `,
})
export class Reveal {
  protected readonly game = inject(GameService);
  readonly view = input.required<RoomView>();

  private readonly now = signal(this.game.serverNow());

  protected readonly items = computed(() => this.view().reveal ?? []);
  /** Worked back from the server's deadline, so every screen in the room shows the same answer at the same time. */
  private readonly elapsed = computed(() => {
    const start = (this.view().deadlineMs ?? 0) - this.items().length * STEP_MS - SCORES_MS;
    return Math.max(0, this.now() - start);
  });
  protected readonly step = computed(() => Math.floor(this.elapsed() / STEP_MS));
  /** The author (or the truth) shows up in the second half of each step. */
  protected readonly unmasked = computed(() => this.elapsed() % STEP_MS > STEP_MS / 2);
  protected readonly current = computed(() => this.items()[this.step()] ?? null);

  constructor() {
    const timer = setInterval(() => this.now.set(this.game.serverNow()), 200);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}
