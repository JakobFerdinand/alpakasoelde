import { describe, expect, it } from 'vitest';
import { base64UrlZuBytes } from '../src/utils/push';

describe('base64UrlZuBytes', () => {
  it('wandelt einen VAPID-Schlüssel ohne Auffüllzeichen in Bytes', () => {
    // 65 Byte: unkomprimierter P-256-Punkt, beginnt mit 0x04.
    const schluessel = Buffer.concat([Buffer.from([4]), Buffer.alloc(64, 251)]).toString(
      'base64url',
    );

    const bytes = base64UrlZuBytes(schluessel);

    expect(bytes).toHaveLength(65);
    expect(bytes[0]).toBe(4);
    expect(bytes[1]).toBe(251);
  });

  it('versteht die URL-sicheren Zeichen - und _', () => {
    expect(Array.from(base64UrlZuBytes('-_-_'))).toEqual([251, 255, 191]);
  });
});
