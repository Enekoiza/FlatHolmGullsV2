// Regenerates the favicon/OG assets and re-encodes the large source photos as WebP.
// Run with: pnpm optimize:images
import { readdir, mkdir } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import sharp from 'sharp';

const root = path.dirname(fileURLToPath(import.meta.url));
const publicDir = path.join(root, '..', 'public');
const iconSource = path.join(root, '..', 'assets-source', 'gull-icon-source.png');

const NAVY = '#0d2430';

async function buildIcons() {
  await sharp(iconSource).resize(48, 48).png({ compressionLevel: 9 }).toFile(path.join(publicDir, 'favicon.png'));

  await sharp(iconSource)
    .resize(180, 180)
    .png({ compressionLevel: 9 })
    .toFile(path.join(publicDir, 'apple-touch-icon.png'));

  const badge = await sharp(iconSource).resize(560, 560).toBuffer();
  await sharp({
    create: { width: 1200, height: 630, channels: 3, background: NAVY },
  })
    .composite([{ input: badge, gravity: 'center' }])
    .png({ compressionLevel: 9 })
    .toFile(path.join(publicDir, 'og-image.png'));

  console.log('✓ favicon.png (48x48), apple-touch-icon.png (180x180), og-image.png (1200x630)');
}

async function convertToWebp(dir, { maxWidth, quality }) {
  const entries = await readdir(dir, { withFileTypes: true });
  for (const entry of entries) {
    if (entry.isDirectory()) {
      await convertToWebp(path.join(dir, entry.name), { maxWidth, quality });
      continue;
    }
    if (!/\.(jpe?g|png)$/i.test(entry.name)) continue;

    const src = path.join(dir, entry.name);
    const dest = src.replace(/\.(jpe?g|png)$/i, '.webp');
    await sharp(src)
      .resize({ width: maxWidth, withoutEnlargement: true })
      .webp({ quality })
      .toFile(dest);
    console.log(`✓ ${path.relative(publicDir, dest)}`);
  }
}

await mkdir(publicDir, { recursive: true });
await buildIcons();
await convertToWebp(path.join(publicDir, 'backgrounds'), { maxWidth: 1920, quality: 75 });
await convertToWebp(path.join(publicDir, 'about'), { maxWidth: 1200, quality: 80 });
