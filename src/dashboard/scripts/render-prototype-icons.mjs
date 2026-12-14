// PROTOTYPE: rendert die drei Icon-Entwürfe (public/prototype-icons/*.svg)
// zu 180x180-PNGs für apple-touch-icon und manifest. Einmal laufen lassen:
//   cd src/dashboard && node scripts/render-prototype-icons.mjs
import { readFile, writeFile } from 'node:fs/promises';
import sharp from 'sharp';

const entwuerfe = ['icon-a', 'icon-b', 'icon-c'];

for (const name of entwuerfe) {
  const svg = await readFile(new URL(`../public/prototype-icons/${name}.svg`, import.meta.url));
  const png = await sharp(svg, { density: 300 }).resize(180, 180).png().toBuffer();
  await writeFile(new URL(`../public/prototype-icons/${name}.png`, import.meta.url), png);
  console.log(`${name}.png geschrieben`);
}
