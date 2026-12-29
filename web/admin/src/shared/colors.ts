import theme from "@config/theme.json";

export function showColors() {
  for (const name of Object.keys(theme.light) as (keyof typeof theme.light)[]) {
    document.documentElement.style.setProperty(
      `--${name}`,
      `light-dark(${theme.light[name]}, ${theme.dark[name]})`,
    );
  }
}
