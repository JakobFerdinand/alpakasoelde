import { describe, expect, it } from 'vitest';
import { seitenMarkdown } from '../src/data/markdown';

describe('seitenMarkdown', () => {
  it('öffnet Links in einem neuen Tab', () => {
    const html = seitenMarkdown('[Burgschänke](https://www.burg-frauenstein.com/)');
    expect(html).toContain(
      '<a target="_blank" rel="noopener noreferrer" href="https://www.burg-frauenstein.com/">',
    );
  });

  it('lässt kein Attribut-Breakout über Anführungszeichen im Linkziel zu', () => {
    const html = seitenMarkdown('[a](https://x.de/"onmouseover="alert(1))');
    expect(html).toContain('href="https://x.de/%22onmouseover=%22alert(1)">a</a>');
    expect(html).not.toContain('onmouseover="');
  });

  it('lässt kein Attribut-Breakout über einen Titel zu', () => {
    const html = seitenMarkdown('[a](https://x.de/ "x"onmouseover="alert(1)")');
    expect(html).not.toContain('title=');
    expect(html).toContain('&quot;x&quot;');
  });

  it('rendert Betonung und Listen', () => {
    const html = seitenMarkdown('Ein **schöner** Tag.\n\n- Preis\n- Dauer');
    expect(html).toContain('<strong>');
    expect(html).toContain('<li>Preis</li>');
  });
});
