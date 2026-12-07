/** Mirrors BluffBoard.Server.Contracts. The server sends each player their own RoomView after every change. */

export type Phase = 'lobby' | 'writing' | 'voting' | 'reveal' | 'final';

export interface PlayerView {
  id: string;
  name: string;
  score: number;
  /** Points won in the last revealed round. */
  gained: number;
  isHost: boolean;
  connected: boolean;
  /** Has written a lie (writing) or voted (voting). */
  done: boolean;
}

export interface PromptView {
  category: string;
  text: string;
}

export interface ChoiceView {
  id: string;
  text: string;
  mine: boolean;
}

export interface RevealView {
  id: string;
  text: string;
  isTruth: boolean;
  authors: string[];
  voters: string[];
  points: number;
}

export interface RoomView {
  code: string;
  phase: Phase;
  round: number;
  totalRounds: number;
  doublePoints: boolean;
  deadlineMs: number | null;
  serverNowMs: number;
  meId: string;
  isHost: boolean;
  players: PlayerView[];
  prompt: PromptView | null;
  myLie: string | null;
  choices: ChoiceView[] | null;
  myVote: string | null;
  reveal: RevealView[] | null;
  customPromptCount: number;
}

export interface JoinResult {
  code: string;
  token: string;
}

export const MAX_LIE_LENGTH = 60;
export const MAX_NAME_LENGTH = 16;
export const MIN_PLAYERS = 3;
