import {build} from 'esbuild';
import {mkdir,copyFile} from 'node:fs/promises';
import {fileURLToPath} from 'node:url';
import {resolve} from 'node:path';
const root=fileURLToPath(new URL('..',import.meta.url));
const output=resolve(root,'dist-demo');
await mkdir(output,{recursive:true});
await build({entryPoints:[resolve(root,'demo/main.ts')],outfile:resolve(output,'app.js'),bundle:true,format:'esm',target:'es2022',tsconfigRaw:{compilerOptions:{experimentalDecorators:true,useDefineForClassFields:false}},logLevel:'warning'});
await copyFile(resolve(root,'demo/index.html'),resolve(output,'index.html'));
