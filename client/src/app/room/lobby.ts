import { Component, ElementRef, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import QRCode from 'qrcode';
import { GameService } from '../game/game.service';
import { MAX_LIE_LENGTH, MIN_PLAYERS, RoomView } from '../game/models';
import { Scoreboard } from './scoreboard';

@Component({
  selector: 'app-lobby',
  imports: [FormsModule, Scoreboard],
  template: `
    <section class="card invite">
      <div>
        <p class="muted">Join at <b>{{ host }}</b> with code</p>
        <p class="big-code">{{ view().code }}</p>
        <button class="link" (click)="copyLink()">{{ copied() ? 'Link copied!' : 'Copy invite link' }}</button>
      </div>
      <canvas #qr aria-label="QR code to join this room"></canvas>
    </section>

    <section class="card">
      <h2>Players ({{ connected() }})</h2>
      <app-scoreboard [players]="view().players" [meId]="view().meId" [ranked]="false" />
      @if (connected() < minPlayers) {
        <p class="muted">Waiting for at least {{ minPlayers }} players…</p>
      }
    </section>

    <section class="card stack">
      <h2>Add an office question</h2>
      <p class="muted">
        Write a question only you know the answer to, like "Before joining us, Ana worked as a _____". Everyone will try
        to bluff it.
      </p>
      <input [(ngModel)]="customText" maxlength="160" placeholder="Question (use _____ for the blank)" />
      <input [(ngModel)]="customAnswer" [maxlength]="maxAnswer" placeholder="The true answer" />
      <button class="secondary" [disabled]="!customText.trim() || !customAnswer.trim()" (click)="addPrompt()">
        Add question
      </button>
      @if (view().customPromptCount > 0) {
        <p class="muted">{{ view().customPromptCount }} office question(s) in the pile.</p>
      }
    </section>

    @if (view().isHost) {
      <section class="card stack">
        <label>
          Rounds
          <select [(ngModel)]="rounds">
            @for (n of roundOptions; track n) {
              <option [ngValue]="n">{{ n }}</option>
            }
          </select>
        </label>
        <button class="primary big" [disabled]="connected() < minPlayers" (click)="game.startGame(rounds)">
          Start the game
        </button>
      </section>
    } @else {
      <p class="muted center">Waiting for the host to start…</p>
    }
  `,
})
export class Lobby {
  protected readonly game = inject(GameService);
  readonly view = input.required<RoomView>();

  private readonly qr = viewChild.required<ElementRef<HTMLCanvasElement>>('qr');

  protected readonly minPlayers = MIN_PLAYERS;
  protected readonly maxAnswer = MAX_LIE_LENGTH;
  protected readonly roundOptions = [3, 5, 6, 8, 10];
  protected readonly host = location.host;
  protected readonly copied = signal(false);
  protected readonly connected = computed(() => this.view().players.filter((p) => p.connected).length);
  protected readonly link = computed(() => `${location.origin}/?code=${this.view().code}`);

  protected rounds = 6;
  protected customText = '';
  protected customAnswer = '';

  constructor() {
    effect(() => {
      QRCode.toCanvas(this.qr().nativeElement, this.link(), { width: 132, margin: 1 });
    });
  }

  protected async copyLink() {
    await navigator.clipboard.writeText(this.link());
    this.copied.set(true);
    setTimeout(() => this.copied.set(false), 2000);
  }

  protected async addPrompt() {
    try {
      await this.game.addCustomPrompt(this.customText, this.customAnswer);
      this.customText = '';
      this.customAnswer = '';
    } catch {
      // The toast shows what went wrong.
    }
  }
}
