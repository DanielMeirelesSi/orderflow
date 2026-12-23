import { validCommand } from './api';
import type { Command } from './api';

const storageKey = (id: string) => `orderflow:inventory:pending:${id}`;
export function restore(id: string): {
  command: Command | null;
  error: string;
} {
  try {
    const raw = sessionStorage.getItem(storageKey(id));
    if (raw === null) return { command: null, error: '' };
    const command: unknown = JSON.parse(raw);
    if (!validCommand(command, id)) throw new Error('Invalid saved operation');
    return { command, error: '' };
  } catch {
    return {
      command: null,
      error:
        'Saved retry information cannot be read. Review balances and history before discarding it: an earlier operation may have completed.',
    };
  }
}
export function remember(command: Command) {
  sessionStorage.setItem(
    storageKey(command.productId),
    JSON.stringify(command),
  );
}
export function forget(id: string, expectedKey?: string) {
  if (expectedKey !== undefined) {
    const raw = sessionStorage.getItem(storageKey(id));
    if (raw === null) return;
    const current: unknown = JSON.parse(raw);
    if (!validCommand(current, id) || current.key !== expectedKey) return;
  }
  sessionStorage.removeItem(storageKey(id));
}
