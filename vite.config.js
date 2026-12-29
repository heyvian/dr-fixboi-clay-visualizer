import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vite';

export default defineConfig({
  root: 'src',
  base: './',
  build: {
    outDir: '../dist',
    assetsDir: 'pages-assets',
    emptyOutDir: true,
    rolldownOptions: {
      input: {
        visualizer: fileURLToPath(new URL('./src/index.html', import.meta.url)),
        grasshopper: fileURLToPath(new URL('./src/grasshopper/index.html', import.meta.url)),
      },
    },
  },
});
