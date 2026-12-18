// @ts-check
import withNuxt from "./.nuxt/eslint.config.mjs";

export default withNuxt({
  rules: {
    // `<br />` and `<br>` render the same and both are in use across the templates. The rule
    // stays on for components and SVG elements, where self-closing is what the markup needs.
    "vue/html-self-closing": [
      "warn",
      {
        html: { void: "any", normal: "always", component: "always" },
        svg: "always",
        math: "always",
      },
    ],
    // Props are declared with TypeScript types. An optional prop without a default is
    // undefined in Vue 3, which is what the components rely on (`class`, `tooltip`, `error`).
    "vue/require-default-prop": "off",
  },
});
