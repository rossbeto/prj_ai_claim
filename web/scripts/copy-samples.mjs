// Copies the synthetic claims (../samples) into public/samples so "Fill sample" can fetch them.
// The Angular CLI only serves assets inside the workspace; public/samples is git-ignored.
import { cpSync, existsSync, mkdirSync, readdirSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const web = join(dirname(fileURLToPath(import.meta.url)), '..');
const from = join(web, '..', 'samples');
const to = join(web, 'public', 'samples');
const wanted = (name) => name === 'narrative.txt' || name === 'expected.json' || name.endsWith('.pdf');

if (!existsSync(from)) {
  console.warn(`copy-samples: ${from} not found; "Fill sample" will not work`);
  process.exit(0);
}
rmSync(to, { recursive: true, force: true });
let count = 0;
for (const sample of readdirSync(from, { withFileTypes: true }).filter((d) => d.isDirectory())) {
  mkdirSync(join(to, sample.name), { recursive: true });
  for (const file of readdirSync(join(from, sample.name)).filter(wanted)) {
    cpSync(join(from, sample.name, file), join(to, sample.name, file));
    count++;
  }
}
console.log(`copy-samples: ${count} files -> public/samples`);
