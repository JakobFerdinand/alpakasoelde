export type Stand<T> = {
  id: string;
  version: number;
  basis: string | null;
  status: string;
  gitStand?: T | null;
  inhalt: T;
  verlauf: {
    version: number;
    inhalt: T;
    von: string;
    am: string;
    commit: string | null;
    aktion: string;
  }[];
};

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
