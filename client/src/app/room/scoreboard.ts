import { Component, input } from '@angular/core';
import { PlayerView } from '../game/models';

/** Players with their scores. `showDone` ticks who has already answered; `showGains` shows last round's points. */
@Component({
  selector: 'app-scoreboard',
  template: `
    <ul class="scoreboard">
      @for (p of players(); track p.id; let i = $index) {
        <li [class.me]="p.id === meId()" [class.away]="!p.connected">
          @if (ranked()) {
            <span class="rank">{{ i + 1 }}</span>
          }
          <span class="name">
            {{ p.name }}
            @if (p.isHost) {
              <span title="Host">👑</span>
            }
            @if (!p.connected) {
              <small>(away)</small>
            }
          </span>
          @if (showDone()) {
            <span class="done" [class.yes]="p.done">{{ p.done ? '✓' : '…' }}</span>
          }
          @if (showGains() && p.gained > 0) {
            <span class="gain">+{{ p.gained }}</span>
          }
          @if (ranked()) {
            <span class="score">{{ p.score }}</span>
          }
        </li>
      }
    </ul>
  `,
})
export class Scoreboard {
  readonly players = input.required<PlayerView[]>();
  readonly meId = input<string>();
  readonly ranked = input(true);
  readonly showDone = input(false);
  readonly showGains = input(false);
}
