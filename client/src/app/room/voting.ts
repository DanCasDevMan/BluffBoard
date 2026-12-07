import { Component, computed, inject, input } from '@angular/core';
import { GameService } from '../game/game.service';
import { RoomView } from '../game/models';

@Component({
  selector: 'app-voting',
  template: `
    <p class="muted center">Which one is the truth?</p>
    <section class="choices">
      @for (c of view().choices; track c.id) {
        <button
          class="choice"
          [class.picked]="c.id === view().myVote"
          [class.mine]="c.mine"
          [disabled]="c.mine"
          (click)="game.vote(c.id)"
        >
          {{ c.text }}
          @if (c.mine) {
            <small>your lie</small>
          }
        </button>
      }
    </section>
    <p class="muted center">
      @if (view().myVote) {
        Vote locked in (you can still change it).
      }
      {{ votedCount() }}/{{ activeCount() }} voted
    </p>
  `,
})
export class Voting {
  protected readonly game = inject(GameService);
  readonly view = input.required<RoomView>();

  private readonly active = computed(() => this.view().players.filter((p) => p.connected));
  protected readonly activeCount = computed(() => this.active().length);
  protected readonly votedCount = computed(() => this.active().filter((p) => p.done).length);
}
