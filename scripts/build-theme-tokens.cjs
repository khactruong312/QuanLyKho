const fs = require("node:fs");
const path = require("node:path");
const theme = require("../design/tailwind.config.cjs").theme.extend;
const lines = ["/* Generated from the unchanged reference Tailwind configuration. */", ":root {"];
for (const [key, value] of Object.entries(theme.colors)) lines.push(`  --${key}: ${value};`);
for (const [key, value] of Object.entries(theme.spacing)) lines.push(`  --${key}: ${value};`);
for (const [key, value] of Object.entries(theme.borderRadius)) lines.push(`  --radius-${key.toLowerCase()}: ${value};`);
for (const [key, [size, options]] of Object.entries(theme.fontSize)) {
  lines.push(`  --${key}-size: ${size};`, `  --${key}-line-height: ${options.lineHeight};`, `  --${key}-weight: ${options.fontWeight};`);
}
lines.push("}", "");
fs.writeFileSync(path.join(__dirname, "../wwwroot/css/theme-tokens.generated.css"), lines.join("\n"));
console.log(`Generated ${Object.keys(theme.colors).length} exact color tokens from the reference.`);
