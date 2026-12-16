import { getEntry, type CollectionEntry } from 'astro:content';

export async function unterseite(id: 'produkte' | 'wollverarbeitung') {
  return mitGalerie(id, (await getEntry('seiten', id))?.data);
}

export async function wanderungen() {
  const id = 'alpaka-wanderungen';
  return mitGalerie(id, (await getEntry('wanderungen', id))?.data);
}

function mitGalerie<T extends CollectionEntry<'seiten' | 'wanderungen'>['data']>(
  id: string,
  data: T | undefined,
) {
  if (!data) throw new Error(`Inhalte für ${id} fehlen`);
  const slides = data.slides.map(({ position, label, ...slide }, index) => {
    const nummer = String(index + 1).padStart(2, '0');
    const kicker =
      id === 'wollverarbeitung' ? `Moment ${nummer}` : label ? `${nummer} · ${label}` : undefined;
    return { ...slide, kicker, focal: `center ${position}%` };
  });
  return { data, slides };
}
