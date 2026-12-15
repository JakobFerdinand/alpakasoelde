export const endpoint = '/api/website/veranstaltungen';

export type Inhalt = {
  title: string;
  summary: string;
  start: string;
  end: string | null;
  location: string | null;
  price: string | null;
  registration: boolean;
  highlights: string[];
  bring: string[];
  contact: { name: string | null; phone: string | null } | null;
  cover: { image: string; alt: string } | null;
  body: string;
};

export type Veranstaltung = {
  id: string;
  version: number;
  basis: string | null;
  status: string;
  gitStand?: Inhalt | null;
  inhalt: Inhalt;
  verlauf: {
    version: number;
    inhalt: Inhalt;
    von: string;
    am: string;
    commit: string | null;
    aktion: string;
  }[];
};

export function neu(): Veranstaltung {
  return {
    id: '',
    version: 0,
    basis: null,
    status: 'Neu',
    verlauf: [],
    inhalt: {
      title: '',
      summary: '',
      start: '',
      end: null,
      location: null,
      price: null,
      registration: true,
      highlights: [],
      bring: [],
      contact: null,
      cover: null,
      body: '',
    },
  };
}

export const adresse = (title: string) =>
  title
    .toLowerCase()
    .replaceAll('ä', 'ae')
    .replaceAll('ö', 'oe')
    .replaceAll('ü', 'ue')
    .replaceAll('ß', 'ss')
    .replace(/[^a-z0-9]+/g, '-')
    .slice(0, 80)
    .replace(/^-|-$/g, '');

export async function foto(file: File): Promise<string> {
  const image = await createImageBitmap(file);
  const scale = Math.min(1, 1800 / Math.max(image.width, image.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(image.width * scale);
  canvas.height = Math.round(image.height * scale);
  const ctx = canvas.getContext('2d')!;
  ctx.fillStyle = 'white';
  ctx.fillRect(0, 0, canvas.width, canvas.height);
  ctx.drawImage(image, 0, 0, canvas.width, canvas.height);
  image.close();
  return canvas.toDataURL('image/jpeg', 0.84);
}
