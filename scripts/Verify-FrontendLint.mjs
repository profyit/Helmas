import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const require = createRequire(new URL('../client/package.json', import.meta.url));
const { ESLint } = require('eslint');
const lint = new ESLint({ cwd: fileURLToPath(new URL('../client', import.meta.url)) });
for (const code of [
  'export function unsafe(value: any): any { return value; }',
  '// eslint-disable-next-line @typescript-eslint/no-explicit-any\nexport const unsafe: any = null;',
]) {
  const [result] = await lint.lintText(code, { filePath: 'src/app/app.ts' });
  assert.ok(result.messages.some(message => message.ruleId === '@typescript-eslint/no-explicit-any' && message.severity === 2),
    'Strict lint must reject explicit any, including attempted inline suppression.');
}
console.log('PASS strict TypeScript rejects unsafe types and inline lint suppression.');
