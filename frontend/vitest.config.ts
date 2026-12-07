import { defineConfig } from 'vitest/config';

// angular.json points the unit-test builder here (runnerConfig).
// Istanbul instruments the code instead of reading the JavaScript engine's own counters,
// so Bun and Node report the same coverage: coverage-v8 under Bun counted 623 statements
// where Node counted 549 (measured 2026-12-07). The builder still checks that
// @vitest/coverage-v8 is installed whenever coverage is on, so both packages stay.
export default defineConfig({
  test: {
    coverage: {
      provider: 'istanbul',
    },
  },
});
