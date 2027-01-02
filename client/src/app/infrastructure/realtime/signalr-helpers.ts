/** Small things every SignalR adapter needs. */

/** After a failed call, how long to wait for the close message that says why. */
export const CLOSE_REASON_WAIT_MS = 1000;

/**
 * The message of a `HubException` thrown on the server, which SignalR passes on as
 * "... HubException: <message>". Anything else is not meant for the learner.
 */
export function serverMessage(error: unknown): string | null {
  const text = error instanceof Error ? error.message : '';
  const marker = 'HubException: ';
  const at = text.indexOf(marker);
  return at >= 0 ? text.slice(at + marker.length).trim() || null : null;
}

/** The JSON hub protocol carries `byte[]` as base64. */
export function toBase64(bytes: Uint8Array): string {
  let binary = '';
  for (let i = 0; i < bytes.length; i++) {
    binary += String.fromCharCode(bytes[i]);
  }
  return btoa(binary);
}

export function fromBase64(text: string): Uint8Array {
  const binary = atob(text);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes;
}

export function delay(ms: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, ms));
}
