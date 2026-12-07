import { Component, effect, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { GameService } from './game/game.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `
    <router-outlet />
    @if (game.error(); as error) {
      <div class="toast" role="alert" (click)="game.error.set(null)">{{ error }}</div>
    }
  `,
})
export class App {
  protected readonly game = inject(GameService);

  constructor() {
    // Errors fade on their own after a few seconds.
    effect((onCleanup) => {
      if (!this.game.error()) return;
      const timer = setTimeout(() => this.game.error.set(null), 4000);
      onCleanup(() => clearTimeout(timer));
    });
  }
}
