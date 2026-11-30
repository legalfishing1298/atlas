import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
export default defineConfig({
  plugins: [react()],
  clearScreen: false,
  build: {
    // Keep legacy max-width media-query syntax intact for the WebKit versions
    // shipped by SteamOS distributions and older macOS releases. Lightning CSS
    // rewrites it to range syntax, which those runtimes can ignore entirely.
    cssMinify: false,
  },
  server: { host: '127.0.0.1', port: 1420, strictPort: true },
  test: { environment: 'jsdom', setupFiles: './src/test-setup.ts', testTimeout: 15000 },
});
