import { Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { GameService } from '../game/game.service';
import { MAX_NAME_LENGTH } from '../game/models';

@Component({
  selector: 'app-home',
  imports: [FormsModule],
  template: `
    <main class="page narrow">
      <header class="hero">
        <h1>Bluff<span>Board</span></h1>
        <p>Make up fake answers. Fool your friends. Find the truth.</p>
      </header>

      <section class="card stack">
        <label>
          Your name
          <input [(ngModel)]="name" [maxlength]="maxName" placeholder="e.g. Daniel" autocomplete="nickname" />
        </label>

        <div class="split">
          <label class="grow">
            Room code
            <input
              [(ngModel)]="roomCode"
              maxlength="4"
              placeholder="ABCD"
              class="code-input"
              autocapitalize="characters"
              (keyup.enter)="join()"
            />
          </label>
          <button class="primary" [disabled]="busy() || !name.trim() || roomCode.trim().length !== 4" (click)="join()">
            Join
          </button>
        </div>

        <div class="divider"><span>or</span></div>

        <button class="secondary" [disabled]="busy() || !name.trim()" (click)="create()">Create a new room</button>
      </section>

      <details class="card how">
        <summary>How to play</summary>
        <ol>
          <li>Everyone gets the same strange question.</li>
          <li>Write a fake answer that sounds true.</li>
          <li>Find the real answer among everyone's lies.</li>
          <li><b>+1000</b> for finding the truth, <b>+500</b> for every player your lie fools.</li>
          <li>The last round counts double.</li>
        </ol>
        <p>Tip: add your own office questions in the lobby. Inside jokes make the best lies.</p>
      </details>
    </main>
  `,
})
export class Home {
  private readonly game = inject(GameService);
  private readonly router = inject(Router);

  /** From a shared join link: /?code=ABCD */
  readonly code = input<string>();

  protected readonly maxName = MAX_NAME_LENGTH;
  protected readonly busy = signal(false);
  protected name = this.game.savedName;
  protected roomCode = '';

  ngOnInit() {
    this.roomCode = (this.code() ?? '').toUpperCase();
  }

  protected create() {
    return this.go(() => this.game.create(this.name));
  }

  protected join() {
    if (!this.name.trim() || this.roomCode.trim().length !== 4) return;
    return this.go(() => this.game.join(this.roomCode, this.name));
  }

  private async go(enter: () => Promise<string>) {
    this.busy.set(true);
    try {
      const code = await enter();
      await this.router.navigate(['/room', code]);
    } catch {
      // The toast shows what went wrong.
    } finally {
      this.busy.set(false);
    }
  }
}
