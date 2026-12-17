import { defineConfig } from 'vitest/config';
import { svelte } from '@sveltejs/vite-plugin-svelte';
export default defineConfig({ plugins: [svelte()], build: { outDir: 'dist', emptyOutDir: true, rollupOptions: { input: { main: 'index.html', forbidden: '403.html', notFound: '404.html' } } }, test: { environment: 'node' } });
