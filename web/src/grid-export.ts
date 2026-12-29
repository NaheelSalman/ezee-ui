import {createGridQuery,pageCount} from './grid-query.ts';
import type {GridQuery} from './grid-query.ts';
export type GridExportFormat='xlsx'|'pdf';
export type GridExportScope='current'|'allMatching'|'pageRange';
export interface GridExportRequest{readonly format:GridExportFormat;readonly scope:GridExportScope;readonly query:GridQuery;readonly fromPage?:number;readonly toPage?:number;}
export type GridExportStatus='queued'|'running'|'completed'|'failed'|'cancelled';
export interface GridExportJob {readonly id:string;readonly status:GridExportStatus;readonly rowsProcessed:number;readonly totalRows:number|null;readonly error:string|null;}
export interface GridExportClient{
 start(request:GridExportRequest,signal:AbortSignal):Promise<GridExportJob>;
 status(id:string,signal:AbortSignal):Promise<GridExportJob>;
 cancel(id:string,signal:AbortSignal):Promise<GridExportJob>;
 download(id:string,signal:AbortSignal):Promise<Blob>;
}
export function createExportRequest(format:GridExportFormat,scope:GridExportScope,query:GridQuery,totalCount:number,fromPage?:number,toPage?:number):GridExportRequest{
 if(format!=='xlsx'&&format!=='pdf')throw new RangeError('Unsupported export format.');
 if(!['current','allMatching','pageRange'].includes(scope))throw new RangeError('Unsupported export scope.');
 const snapshot=createGridQuery(query);
 const pages=pageCount(snapshot,totalCount);
 if(scope==='pageRange'){
  if(!Number.isInteger(fromPage)||!Number.isInteger(toPage)||fromPage!<1||toPage!<fromPage!||toPage!>pages)throw new RangeError('Choose a valid page range.');
  return Object.freeze({format,scope,query:snapshot,fromPage,toPage});
 }
 return Object.freeze({format,scope,query:snapshot});
}
export function terminal(status:GridExportStatus):boolean{return status==='completed'||status==='failed'||status==='cancelled';}
export function decodeJob(value:unknown):GridExportJob{
 if(typeof value!=='object'||value===null)throw Error('Invalid export status.');
 const x=value as Partial<GridExportJob>;
 if(typeof x.id!=='string'||!/^[A-Za-z0-9_-]{1,128}$/.test(x.id)||!['queued','running','completed','failed','cancelled'].includes(x.status??'')||
 !Number.isInteger(x.rowsProcessed)||x.rowsProcessed!<0||x.totalRows!==null&&(!Number.isInteger(x.totalRows)||x.totalRows!<0||x.rowsProcessed!>x.totalRows!))throw Error('Invalid export status.');
 return Object.freeze({id:x.id,status:x.status!,rowsProcessed:x.rowsProcessed!,totalRows:x.totalRows!,error:x.status==='failed'?'Export failed. Please try again.':null});
}
export function createHttpGridExporter(path='/api/exports',fetcher:typeof fetch=fetch):GridExportClient{
 const base=path.replace(/\/$/,'');
 const jobPath=(id:string)=>base+'/'+encodeURIComponent(id);
 async function json(url:string,init:RequestInit):Promise<GridExportJob>{
  const r=await fetcher(url,{credentials:'same-origin',...init});
  if(!r.ok)throw Error('Export request failed.');
  return decodeJob(await r.json());
 }
 return {
  start:(request,signal)=>json(base,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(request),signal}),
  status:(id,signal)=>json(jobPath(id),{signal}),
  cancel:(id,signal)=>json(jobPath(id),{method:'DELETE',signal}),
  async download(id,signal){const r=await fetcher(jobPath(id)+'/download',{credentials:'same-origin',signal});if(!r.ok)throw Error('Download failed.');return r.blob();}
 };
}
