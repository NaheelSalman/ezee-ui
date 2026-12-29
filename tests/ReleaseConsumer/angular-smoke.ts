import { EzeeDataGrid, EzeeGridExport, createGridQuery, createExportRequest, type GridQuery } from 'ezee-ui-angular';
const query: GridQuery = createGridQuery({pageSize: 2, pageIndex: 1});
const request = createExportRequest('xlsx', 'current', query, 9);
export { EzeeDataGrid, EzeeGridExport, request };
