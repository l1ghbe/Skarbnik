// Writes .br and .gz next to every compressible file of the built SPA, once, at image build time.
// The gateway serves these instead of the original when the browser accepts them (src/Gateway/StaticAssets.cs),
// so the best compression levels cost nothing per request. Node's built-in zlib only: no extra dependency.
// Usage: node scripts/precompress.mjs dist
import { readdir, readFile, writeFile } from 'node:fs/promises';
import { join, extname } from 'node:path';
import { brotliCompressSync, gzipSync, constants } from 'node:zlib';

const root = process.argv[2];
if (!root) {
  console.error('usage: node scripts/precompress.mjs <dir>');
  process.exit(2);
}

// Fonts (woff2) and images are already compressed; compressing them again only wastes bytes.
const compressible = new Set(['.js', '.mjs', '.css', '.html', '.svg', '.json', '.txt', '.webmanifest']);
const minBytes = 1024; // below this, headers outweigh the saving

let original = 0;
let brotli = 0;
for (const entry of await readdir(root, { recursive: true, withFileTypes: true })) {
  if (!entry.isFile() || !compressible.has(extname(entry.name))) continue;
  const path = join(entry.parentPath, entry.name);
  const bytes = await readFile(path);
  if (bytes.length < minBytes) continue;

  const br = brotliCompressSync(bytes, {
    params: {
      [constants.BROTLI_PARAM_QUALITY]: constants.BROTLI_MAX_QUALITY,
      [constants.BROTLI_PARAM_SIZE_HINT]: bytes.length,
    },
  });
  const gz = gzipSync(bytes, { level: constants.Z_BEST_COMPRESSION });
  // A variant that is not smaller is never worth serving.
  if (br.length < bytes.length) await writeFile(`${path}.br`, br);
  if (gz.length < bytes.length) await writeFile(`${path}.gz`, gz);
  original += bytes.length;
  brotli += Math.min(br.length, bytes.length);
}

console.log(`precompressed: ${(original / 1024).toFixed(1)} KB -> ${(brotli / 1024).toFixed(1)} KB brotli`);
