import { Component, computed, inject, input } from '@angular/core';
import { GameService } from '../game/game.service';
import { RoomView } from '../game/models';
import { Scoreboard } from './scoreboard';

@Component({
  selector: 'app-final',
  imports: [Scoreboard],
  template: `
    <section class="podium">
      @for (p of podium(); track p.id; let i = $index) {
        <div class="place" [class]="'p' + (i + 1)">
          <span class="medal">{{ medals[i] }}</span>
          <b>{{ p.name }}</b>
          <span>{{ p.score }}</span>
        </div>
      }
    </section>

    <section class="card">
      <h2>Final scores</h2>
      <app-scoreboard [players]="view().players" [meId]="view().meId" />
    </section>

    @if (view().isHost) {
      <div class="split">
        <button class="secondary" (click)="game.backToLobby()">Back to lobby</button>
        <button class="primary" (click)="game.startGame(view().totalRounds)">Play again</button>
      </div>
    } @else {
      <p class="muted center">Waiting for the host…</p>
    }
  `,
})
export class Final {
  protected readonly game = inject(GameService);
  readonly view = input.required<RoomView>();

  protected readonly medals = ['🥇', '🥈', '🥉'];
  protected readonly podium = computed(() => this.view().players.slice(0, 3));
}
