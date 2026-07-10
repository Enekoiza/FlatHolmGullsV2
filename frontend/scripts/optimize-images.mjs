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

// The source is a gull on a grey circle inside a white square. We keep the grey
// circle as the icon background and only drop the white corners, so the icon
// renders as a circle instead of a square. A soft (anti-aliased) edge avoids a
// jagged circle outline.
async function extractGull() {
  const { data, info } = await sharp(iconSource).ensureAlpha().raw().toBuffer({ resolveWithObject: true });
  const { width: W, height: H, channels: C } = info;
  const cx = (W - 1) / 2;
  const cy = (H - 1) / 2;
  const R = Math.min(W, H) / 2;
  const feather = R * 0.01; // ~1% soft edge

  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const dist = Math.hypot(x - cx, y - cy);
      if (dist <= R - feather) continue;
      const p = (y * W + x) * C;
      if (dist >= R) {
        data[p + 3] = 0;
      } else {
        // Anti-alias the last feather-wide band.
        const k = (R - dist) / feather;
        data[p + 3] = Math.round(data[p + 3] * k);
      }
    }
  }

  return sharp(data, { raw: { width: W, height: H, channels: C } }).png().toBuffer();
}

async function buildIcons() {
  const gull = await extractGull();

  await sharp(gull)
    .resize(48, 48, { fit: 'contain', background: { r: 0, g: 0, b: 0, alpha: 0 } })
    .png({ compressionLevel: 9 })
    .toFile(path.join(publicDir, 'favicon.png'));

  await sharp(gull)
    .resize(180, 180, { fit: 'contain', background: { r: 0, g: 0, b: 0, alpha: 0 } })
    .png({ compressionLevel: 9 })
    .toFile(path.join(publicDir, 'apple-touch-icon.png'));

  // OG preview needs an opaque background — put the white gull on the brand navy.
  const badge = await sharp(gull).resize(480, 480, { fit: 'inside' }).toBuffer();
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
