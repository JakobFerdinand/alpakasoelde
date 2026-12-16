import { describe, expect, it } from 'vitest';
import { seitenMarkdown } from '../src/data/markdown';

describe('seitenMarkdown', () => {
  it('macht nur HTTPS-Links anklickbar, auch bei GFM-Autolinks', () => {
    const html = seitenMarkdown(
      'http://foo.de www.foo.de [Tipp](http://foo.de) https://www.foo.de',
    );
    expect(html.match(/<a /g)).toHaveLength(1);
    expect(html).toContain('href="https://www.foo.de"');
    expect(html).toContain('http://foo.de www.foo.de Tipp');
  });

  it('behält Vergleiche bei und rendert kein HTML', () => {
    const html = seitenMarkdown('Gewicht < 5 kg <b>Text</b>');
    expect(html).toContain('&lt; 5 kg');
    expect(html).not.toContain('<b>');
  });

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
