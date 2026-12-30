import { fileURLToPath } from 'node:url';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  server: {
    proxy: {
      // Aspire sets API_HTTP(S). The fallback matches the API's own launch profile.
      '/api': {
        target: process.env.API_HTTPS || process.env.API_HTTP || 'http://localhost:5180',
        changeOrigin: true,
        secure: false,
      },
    },
  },
  test: { environment: 'jsdom', setupFiles: './src/test-setup.ts', include: ['src/**/*.test.tsx'] },
});
