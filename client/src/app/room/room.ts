import { Component, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { GameService } from '../game/game.service';
import { Countdown } from './countdown';
import { Final } from './final';
import { Lobby } from './lobby';
import { Reveal } from './reveal';
import { Voting } from './voting';
import { Writing } from './writing';

/** /room/:code — picks the screen for the room's current phase. */
@Component({
  selector: 'app-room',
  imports: [Countdown, Lobby, Writing, Voting, Reveal, Final],
  template: `
    @if (game.state(); as view) {
      <header class="topbar">
        <button class="link" (click)="leave()">← Leave</button>
        <span class="room-code">{{ view.code }}</span>
        @if (view.round > 0 && view.phase !== 'lobby' && view.phase !== 'final') {
          <span class="muted">Round {{ view.round }}/{{ view.totalRounds }}</span>
        }
        <app-countdown [deadlineMs]="view.phase === 'reveal' ? null : view.deadlineMs" />
      </header>

      @if (game.status() === 'reconnecting') {
        <p class="banner">Connection lost, reconnecting…</p>
      }

      <main class="page narrow">
        @if (view.prompt; as prompt) {
          <section class="card prompt">
            <span class="category">
              {{ prompt.category }}
              @if (view.doublePoints) {
                <b class="double">· Double points!</b>
              }
            </span>
            <h1>{{ prompt.text }}</h1>
          </section>
        }

        @switch (view.phase) {
          @case ('lobby') {
            <app-lobby [view]="view" />
          }
          @case ('writing') {
            <app-writing [view]="view" />
          }
          @case ('voting') {
            <app-voting [view]="view" />
          }
          @case ('reveal') {
            <app-reveal [view]="view" />
          }
          @case ('final') {
            <app-final [view]="view" />
          }
        }
      </main>
    } @else {
      <main class="page narrow center"><p class="muted">Joining room…</p></main>
    }
  `,
})
export class Room {
  protected readonly game = inject(GameService);
  private readonly router = inject(Router);

  readonly code = input.required<string>();

  async ngOnInit() {
    const code = this.code().toUpperCase();
    if (this.game.state()?.code === code) return;
    // Opened by link or refreshed: rejoin if this browser was in the room, otherwise ask for a name first.
    if (!(await this.game.rejoin(code))) await this.router.navigate(['/'], { queryParams: { code } });
  }

  protected async leave() {
    await this.game.leave();
    await this.router.navigate(['/']);
  }
}
