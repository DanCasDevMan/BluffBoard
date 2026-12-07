import { Injectable, computed, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { JoinResult, RoomView } from './models';

type ConnectionStatus = 'offline' | 'connecting' | 'online' | 'reconnecting';

const NAME_KEY = 'bluffboard.name';
const tokenKey = (code: string) => `bluffboard.token.${code.toUpperCase()}`;

/** The one connection to the game server, and the latest view of the room this player is in. */
@Injectable({ providedIn: 'root' })
export class GameService {
  private readonly hub: HubConnection = new HubConnectionBuilder()
    .withUrl('/hubs/game')
    .withAutomaticReconnect([0, 1000, 2000, 5000, 5000, 10000, 10000, 30000])
    .configureLogging(LogLevel.Warning)
    .build();

  private starting?: Promise<void>;
  /** serverTime - localTime, so countdowns agree on every device. */
  private clockOffset = 0;

  readonly state = signal<RoomView | null>(null);
  readonly status = signal<ConnectionStatus>('offline');
  readonly error = signal<string | null>(null);

  readonly me = computed(() => {
    const s = this.state();
    return s?.players.find((p) => p.id === s.meId) ?? null;
  });

  constructor() {
    this.hub.on('state', (view: RoomView) => {
      this.clockOffset = view.serverNowMs - Date.now();
      this.state.set(view);
    });
    this.hub.onreconnecting(() => this.status.set('reconnecting'));
    this.hub.onreconnected(async () => {
      this.status.set('online');
      // A new connection id: tell the server which player this is again.
      const code = this.state()?.code;
      if (code) await this.rejoin(code);
    });
    this.hub.onclose(() => this.status.set('offline'));
  }

  get savedName(): string {
    return localStorage.getItem(NAME_KEY) ?? '';
  }

  serverNow(): number {
    return Date.now() + this.clockOffset;
  }

  async create(name: string): Promise<string> {
    const result = await this.invoke<JoinResult>('CreateRoom', name.trim());
    return this.remember(result, name);
  }

  async join(code: string, name: string): Promise<string> {
    const result = await this.invoke<JoinResult>('JoinRoom', code.trim().toUpperCase(), name.trim());
    return this.remember(result, name);
  }

  /** Back into a room this browser was in before (refresh, dropped Wi-Fi). False if that is no longer possible. */
  async rejoin(code: string): Promise<boolean> {
    // This tab's own token first: two tabs of one browser in one room are two players.
    const token = sessionStorage.getItem(tokenKey(code)) ?? localStorage.getItem(tokenKey(code));
    if (!token) return false;
    try {
      await this.call('Rejoin', [code.toUpperCase(), token], true);
      return true;
    } catch {
      this.forget(code);
      return false;
    }
  }

  async leave(): Promise<void> {
    const code = this.state()?.code;
    if (code) this.forget(code);
    this.state.set(null);
    await this.invoke('Leave').catch(() => undefined);
  }

  startGame = (rounds: number) => this.invoke('StartGame', rounds);
  addCustomPrompt = (text: string, answer: string) => this.invoke('AddCustomPrompt', text, answer);
  submitLie = (text: string) => this.invoke('SubmitLie', text);
  vote = (choiceId: string) => this.invoke('Vote', choiceId);
  next = () => this.invoke('Next');
  backToLobby = () => this.invoke('BackToLobby');

  private remember(result: JoinResult, name: string): string {
    localStorage.setItem(NAME_KEY, name.trim());
    // Session storage survives a refresh of this tab; local storage survives a phone closing the tab.
    sessionStorage.setItem(tokenKey(result.code), result.token);
    localStorage.setItem(tokenKey(result.code), result.token);
    return result.code;
  }

  private forget(code: string) {
    sessionStorage.removeItem(tokenKey(code));
    localStorage.removeItem(tokenKey(code));
  }

  private async connect(): Promise<void> {
    if (this.hub.state === HubConnectionState.Connected) return;
    this.starting ??= (async () => {
      this.status.set('connecting');
      try {
        await this.hub.start();
        this.status.set('online');
      } catch (e) {
        this.status.set('offline');
        throw e;
      } finally {
        this.starting = undefined;
      }
    })();
    return this.starting;
  }

  private invoke<T = void>(method: string, ...args: unknown[]): Promise<T> {
    return this.call<T>(method, args, false);
  }

  /** Calls the server. Rule errors ("Someone already has that name") land in `error` for the toast, and rethrow. */
  private async call<T>(method: string, args: unknown[], quiet: boolean): Promise<T> {
    try {
      await this.connect();
      const result = await this.hub.invoke<T>(method, ...args);
      this.error.set(null);
      return result;
    } catch (e) {
      if (!quiet) this.error.set(readable(e));
      throw e;
    }
  }
}

/** "An unexpected error occurred invoking 'X' on the server. HubException: Pick a name first." → "Pick a name first." */
function readable(e: unknown): string {
  const message = e instanceof Error ? e.message : String(e);
  const hubMessage = message.split('HubException: ')[1];
  if (hubMessage) return hubMessage;
  if (/connection|fetch|negotiat/i.test(message)) return "Can't reach the game server. Check your connection.";
  return 'Something went wrong. Try again.';
}
