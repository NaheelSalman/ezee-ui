import '@angular/compiler';
import { EzeeDataGrid, EzeeGridExport, createGridQuery, createExportRequest } from 'ezee-ui-angular';
const query = createGridQuery({pageSize: 2, pageIndex: 1});
if (typeof EzeeDataGrid !== 'function' || typeof EzeeGridExport !== 'function' ||
    createExportRequest('xlsx', 'current', query, 9).query.pageIndex !== 1) {
    throw new Error('Angular candidate failed public import and export query smoke.');
}
console.log('Angular package consumption passed.');
