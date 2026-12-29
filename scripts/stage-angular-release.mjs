// Keep the development package private. Only the isolated, built release candidate is publishable metadata.
import { cpSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';

const source = resolve('web/dist');
const target = resolve('artifacts/angular-stage');
const development = JSON.parse(readFileSync('web/package.json', 'utf8'));
const built = JSON.parse(readFileSync(resolve(source, 'package.json'), 'utf8'));
if (development.private !== true || built.private !== true || development.name !== built.name ||
    development.version !== built.version || built.license !== 'MIT') {
  throw new Error('Unexpected Angular source or dist package identity/private marker.');
}
if (existsSync(target)) throw new Error('Remove the previous release staging directory before trying again.');
mkdirSync(resolve('artifacts'), {recursive:true});
cpSync(source, target, {recursive:true});
built.private = false; // Only in this standalone staged copy; no publishing performed.
writeFileSync(resolve(target, 'package.json'), JSON.stringify(built, null, 2) + '\n');
console.log('Staged Angular package for local packing only.');
