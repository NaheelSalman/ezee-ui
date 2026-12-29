# Ezee UI — native WPF gallery

Run on Windows with the .NET 10 SDK:

```powershell
dotnet run --project samples/EzeeUI.Wpf.Gallery
```

The gallery is a real WPF window using original Ezee UI controls with synthetic data. To reproduce the native light/dark visual captures and smoke assertions on Windows:

```powershell
dotnet run --project samples/EzeeUI.Wpf.Gallery -c Release -- --capture .\artifacts\wpf-gallery
```

This launches the WPF app on its STA thread, checks local paging/search/sort, hidden columns, collection changes, number bounds and theme resources, then lays out the actual WPF visual tree at its designed 1288×780 size and renders it to two PNGs (independent of the hosted desktop work area). The CI job uploads these PNGs and its smoke report as an artifact. Linux cross-compilation is not a visual or Windows runtime test.

## Minimal local grid

Merge Light (or Dark) once in application resources, then bind a finite DTO collection. No manually defined grid columns, search controls or pager needed.

```xml
<ResourceDictionary Source="pack://application:,,,/EzeeUI.Wpf;component/Themes/Light.xaml"/>
```

```xml
<ezee:EzeePagedDataGrid ItemsSource="{Binding Orders}"/>
```

The WPF namespace is `xmlns:ezee="clr-namespace:EzeeUI.Wpf;assembly=EzeeUI.Wpf"`.

- Infers scalar display properties, humanizes headers and excludes sensitive-looking property names by default. **Property inference is not authorization. Only supply allowed display DTOs.**
- `HiddenColumns="{Binding HiddenColumnNames}"` excludes those properties from auto-columns, local search and sorting. Assign a new list to change hidden columns.
- Local global search is ordinal case-insensitive across displayed string properties only. Use `SearchFields="{Binding SearchableTextFields}"` to explicitly narrow that set; numeric/date/hidden properties are excluded. Remote database filtering must be implemented server-side using explicit allowlists and suitable indexes. Header sorting applies to the whole filtered snapshot, not merely the visible page.
- `PageSize` supports 1–250; controls provide common sizes. `SearchText` and `SelectedItem` support binding; `TotalCount` and `PageIndex` are read-only dependency properties. `SortBy`, `GoToPage` and `Refresh` are available for code-behind/commands.
- Observable collection additions/removals update the local snapshot. Call `Refresh()` after editing a DTO property. Like other native WPF controls, mutate UI-bound data on the dispatcher thread.
- Local mode accepts at most 50,000 homogeneous, non-null DTO rows and materializes a snapshot. It does **not** automatically convert an EF/SQL/IQueryable source into database pagination. Use the separate `IGridDataSource<T>` contract with server-side paging/authorization for remote or very large datasets. Use native `EzeeDataGrid` directly (existing API unchanged) when supplying your own page or defining advanced explicit columns.

## Native typed controls

```xml
<ezee:EzeeButton Content="Save" IsPrimary="True" Command="{Binding SaveCommand}"/>
<ezee:EzeeTextBox Text="{Binding CustomerName}" AutomationProperties.Name="Customer name"/>
<ezee:EzeeComboBox ItemsSource="{Binding Regions}" SelectedItem="{Binding Region}" AutomationProperties.Name="Region"/>
<ezee:EzeeSwitch Content="Notifications" IsChecked="{Binding NotificationsEnabled}"/>
<ezee:EzeeNumberBox Value="{Binding PollMinutes}" Minimum="1" Maximum="250" Step="5" InputLabel="Poll minutes"/>
```

Buttons, text fields and combo boxes retain native WPF behavior. Switches retain CheckBox keyboard and automation semantics. The number editor clamps to its configured integer bounds, supports the stepper buttons, Up/Down, Enter to commit and Escape to restore the current accepted value, and exposes a two-way Value. Light/Dark dictionaries provide themed components rather than a browser UI framework.
