import { defineConfig } from 'vitest/config';
import type { Plugin } from 'postcss';
import { svelte } from '@sveltejs/vite-plugin-svelte';
// iOS lässt :hover nach dem Antippen haften (z. B. bleibt ein Filterknopf eingefärbt).
// Deshalb gelten alle Hover-Regeln nur für Geräte mit Maus.
const hoverNurMitMaus: Plugin = {
  postcssPlugin: 'hover-nur-mit-maus',
  Once(root, { AtRule }) {
    root.walkRules(/:hover/, (rule) => {
      // Schon eingepackt (auch die hier selbst erzeugten Regeln): nichts zu tun.
      const eltern = rule.parent;
      if (
        eltern?.type === 'atrule' &&
        (eltern as InstanceType<typeof AtRule>).params === '(hover: hover)'
      )
        return;
      const hover = rule.selectors.filter((selector) => selector.includes(':hover'));
      const rest = rule.selectors.filter((selector) => !selector.includes(':hover'));
      const media = new AtRule({ name: 'media', params: '(hover: hover)' });
      media.append(rule.clone({ selectors: hover }));
      rule.after(media);
      if (rest.length) rule.selectors = rest;
      else rule.remove();
    });
  },
};

export default defineConfig({
  plugins: [svelte()],
  css: { postcss: { plugins: [hoverNurMitMaus] } },
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    rollupOptions: { input: { main: 'index.html', forbidden: '403.html', notFound: '404.html' } },
  },
  test: { environment: 'node' },
});
