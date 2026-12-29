# Ezee UI

**Developer-friendly UI components. Free, open source, MIT-licensed.**

Ezee UI aims to give solo developers, freelancers and small teams a practical library of high-quality controls for .NET desktop and Angular. Inspired by the developer experience of Telerik, Syncfusion, PrimeNG and shadcn, Ezee is an independent project with original code and its own design system.

> 🚧 **Early development:** no NuGet or npm releases yet. The public APIs may change. This repository is the initial foundation, not a production-ready component suite.

## Current foundation

| Package (planned registry identity) | Current source |
|---|---|
| `EzeeUI.Core` | Bounded page and sort/search query contracts, data provider interface; compiles for net45, net48 and net10.0. |
| `EzeeUI.Wpf` | Native WPF PageBar and virtualized DataGrid styles for light/dark themes; compiles for net48 and net10.0-windows. |
| `ezee-ui-angular` | Standalone paged data grid, controlled query and selection events, sortable columns and filtering; Angular 21 package build and TypeScript tests. |

**Compilation is not runtime certification.** Native Windows UI smoke tests and Angular 21/22 consumer and browser tests are required before a public preview. .NET Framework 4.5 is an unsupported Microsoft runtime; this repository only demonstrates that the current Core contract compiles for it. Full UI compatibility is not promised.

## Try the source

Prerequisites: .NET 10 SDK, Windows for running WPF, Node.js 24 and npm.

```bash
dotnet build src/EzeeUI.Core
dotnet build src/EzeeUI.Wpf
dotnet run --project tests/EzeeUI.Core.Tests
cd web
npm ci
npm test
npm run build
```

Local package generation (not published):

```bash
dotnet pack src/EzeeUI.Core -c Release -o artifacts
dotnet pack src/EzeeUI.Wpf -c Release -o artifacts
cd web
npm run build
npm pack ./dist --dry-run
```

### WPF

Merge either resource dictionary into `Application.Resources`, then use the native DataGrid style. Bind `PageBar.PageIndex`, `PageSize`, `TotalCount` and `Busy`; handle `PageRequested` in your data provider.

```xml
<ResourceDictionary Source="pack://application:,,,/EzeeUI.Wpf;component/Themes/Light.xaml" />
```

### Angular

Import `EzeeDataGrid` from the built library. Supply rows, columns, a stable row key, total count, current query and loading state; handle `queryChange` to load that page from the application's API. Keep tenant scope, sort allowlists, limits and parameterized search on the server. Cancel obsolete requests and ignore stale responses.

## Roadmap

1. Original, accessible forms, buttons, input, toggles, dropdowns, numeric controls and dialogs.
2. DataGrid page-size control, real lazy backend fetching, viewport virtualization, selection and keyboard support, resilient loading/error states.
3. Component gallery, docs, CI and tested preview packages.
4. WinForms and Blazor adapters; tested legacy Framework compatibility where feasible.

Every release must have tests, versioned source, clear compatibility and release notes. No paywall for components and no claims of support until verified.

## License

[MIT](LICENSE). Contributions are welcome; please open an issue for ideas, bugs or accessibility problems.
