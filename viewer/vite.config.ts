import { readFileSync } from 'node:fs';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

function elkHeaders(chunk: { isEntry: boolean }): string {
  if (!chunk.isEntry) return '';
  const source = readFileSync(new URL('node_modules/elkjs/lib/elk-api.js', import.meta.url), 'utf8');
  const headers = source.match(/\/\*{3,}\s+\* Copyright[^]*?\*\//g);
  if (headers === null) throw new Error('elkjs/lib/elk-api.js holds no copyright header to keep');
  return headers.join('\n');
}

export default defineConfig({
  base: './',
  plugins: [react()],
  build: { rolldownOptions: { output: { postBanner: elkHeaders } } },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.test.{ts,tsx}', 'fixtures/**/*.test.ts'],
    setupFiles: ['src/testSetup.ts'],
    coverage: {
      provider: 'istanbul',
      include: ['src/**/*.{ts,tsx}'],
      exclude: [
        'src/**/*.test.{ts,tsx}',
        'src/testSetup.ts',
        'src/api/types.ts',
        'src/app/appTestKit.tsx',
        'src/app/recordingFlow.tsx',
      ],
      reporter: ['text', 'lcov'],
      reportsDirectory: 'coverage',
    },
  },
});
