import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { GameService } from '../game/game.service';

/** Seconds left until a server deadline, in step with the server's clock. */
@Component({
  selector: 'app-countdown',
  template: `
    @if (seconds() !== null) {
      <span class="countdown" [class.hurry]="seconds()! <= 10">{{ seconds() }}</span>
    }
  `,
})
export class Countdown {
  private readonly game = inject(GameService);
  readonly deadlineMs = input<number | null>(null);

  private readonly now = signal(this.game.serverNow());

  protected readonly seconds = computed(() => {
    const deadline = this.deadlineMs();
    if (deadline === null) return null;
    return Math.max(0, Math.ceil((deadline - this.now()) / 1000));
  });

  constructor() {
    const timer = setInterval(() => this.now.set(this.game.serverNow()), 250);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}
