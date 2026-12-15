import { getEntry } from 'astro:content';

export async function unterseite(id: 'alpaka-wanderungen' | 'produkte' | 'wollverarbeitung') {
  const entry = await getEntry('seiten', id);
  if (!entry) throw new Error(`Inhalte für ${id} fehlen`);
  const { data } = entry;
  const slides = data.slides.map(({ position, label, ...slide }, index) => {
    const nummer = String(index + 1).padStart(2, '0');
    const kicker =
      id === 'wollverarbeitung' ? `Moment ${nummer}` : label ? `${nummer} · ${label}` : undefined;
    return { ...slide, kicker, focal: `center ${position}%` };
  });
  return { data, slides };
}
