// PreToolUse hook: keeps an agent's file edits inside the paths it owns.
// usage: node own.mjs <path>... ; a trailing "/" means a folder, a leading "!" an exception.
import { readFileSync } from 'node:fs';
import { relative, resolve } from 'node:path';

const root = process.env.CLAUDE_PROJECT_DIR ?? process.cwd();
const { tool_input: input } = JSON.parse(readFileSync(0, 'utf8'));
const file = relative(root, resolve(root, input.file_path ?? input.notebook_path));

const rules = process.argv.slice(2);
const matches = (rule) => (rule.endsWith('/') ? file.startsWith(rule) : file === rule);
const denied = rules.filter((r) => r.startsWith('!')).some((r) => matches(r.slice(1)));
const owned = rules.filter((r) => !r.startsWith('!')).some(matches);

if (denied || !owned) {
  console.error(
    `${file} is not yours to change. You own: ${rules.join(' ')}. ` +
      'Do not work around this with the shell. Report the change you need in your final message.',
  );
  process.exit(2);
}
