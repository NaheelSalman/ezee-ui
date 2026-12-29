#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
cp -R demo src "$tmp/"
# Install the already-built Angular 21 package into a clean Angular 22 consumer.
archive="$(npm pack --ignore-scripts --pack-destination "$tmp" ./dist --silent)"
cat > "$tmp/package.json" <<'JSON'
{"name":"ezee-angular22-compatibility-smoke","private":true,"type":"module","dependencies":{"@angular/common":"22.3.4","@angular/compiler":"22.3.4","@angular/core":"22.3.4","@angular/platform-browser":"22.3.4","esbuild":"0.28.2","playwright":"1.62.1","rxjs":"7.8.2","tslib":"2.8.1"}}
JSON
cd "$tmp"
npm install --ignore-scripts --no-audit --no-fund "./$archive"
# Exercise the published package entry point, not repository source imports.
sed -i "s|'../dist/fesm2022/ezee-ui-angular.mjs'|'ezee-ui-angular'|;s|'../dist/types/ezee-ui-angular.d.ts'|'ezee-ui-angular'|" demo/main.ts
node demo/build.mjs
node demo/smoke.mjs
