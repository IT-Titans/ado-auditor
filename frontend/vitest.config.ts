import { defineConfig } from "vitest/config";
import { defineVitestProject } from "@nuxt/test-utils/config";

export default defineConfig({
  test: {
    projects: [
      // The server routes, middleware and utilities run in Nitro and never inside the Vue
      // application, so their tests need no Nuxt runtime and no DOM.
      {
        test: {
          name: "server",
          include: ["server/**/*.test.ts"],
          environment: "node",
        },
      },
      // Everything under app/ is tested inside a running Nuxt application.
      await defineVitestProject({
        test: {
          name: "app",
          include: ["app/**/*.test.ts"],
          environment: "nuxt",
          // @nuxt/test-utils starts the application in a beforeAll hook of every test file.
          // That takes longer than the default of 10 s on a cold cache or a small CI agent.
          hookTimeout: 120_000,
        },
      }),
    ],
    reporters: ["default", "junit"],
    outputFile: {
      junit: "./test-results/junit.xml",
    },
    coverage: {
      provider: "v8",
      reporter: ["text-summary", "text", "cobertura", "html"],
      reportsDirectory: "./coverage",
      // Logic only: Vue single-file components are left out on purpose, most of their body
      // is template rendering rather than logic. The logic of the components lives in
      // app/utils and app/composables. The three forms are the exception, because their
      // validation and their handling of the answer sit in the component itself; they are
      // measured on their own, see the threshold below.
      include: [
        "app/composables/**/*.ts",
        "app/utils/**/*.ts",
        "app/middleware/**/*.ts",
        "app/lib/**/*.ts",
        "app/plugins/**/*.ts",
        "app/components/form/*.vue",
        "server/**/*.ts",
      ],
      exclude: [
        "**/*.d.ts",
        "**/__tests__/**",
        "**/*.test.ts",
        "**/*.spec.ts",
      ],
      thresholds: {
        lines: 90,
        statements: 90,
        functions: 90,
        branches: 90,
        // The forms also count towards the global figures above. This entry checks the three
        // of them on their own as well, so a weak form cannot hide behind the utilities.
        "app/components/form/*.vue": {
          lines: 90,
          statements: 90,
          functions: 90,
          branches: 90,
        },
      },
    },
  },
});
