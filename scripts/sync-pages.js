import { copyFileSync, cpSync, existsSync, mkdirSync, rmSync, writeFileSync } from 'node:fs';

const pages = ['index.html', 'grasshopper/index.html'];
const build = new URL('../dist/', import.meta.url);
const published = new URL('../', import.meta.url);
const builtAssets = new URL('pages-assets/', build);
const publishedAssets = new URL('pages-assets/', published);

if (!pages.every(page => existsSync(new URL(page, build))) || !existsSync(builtAssets)) {
  throw new Error('Run npm run build before updating GitHub Pages files.');
}

rmSync(publishedAssets, { recursive: true, force: true });
cpSync(builtAssets, publishedAssets, { recursive: true });

const licenses = new URL('licenses/', publishedAssets);
mkdirSync(licenses, { recursive: true });
for (const packageName of ['three', '@fontsource/archivo-black', '@fontsource/dm-sans', '@fontsource/ibm-plex-mono']) {
  const filename = packageName.split('/').at(-1) + '.txt';
  copyFileSync(new URL(`../node_modules/${packageName}/LICENSE`, import.meta.url), new URL(filename, licenses));
}

for (const page of pages) {
  copyFileSync(new URL(page, build), new URL(page, published));
}
writeFileSync(new URL('../.nojekyll', import.meta.url), '');
