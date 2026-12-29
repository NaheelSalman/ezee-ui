using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace EzeeUI.Export;

internal interface IExportWriter : IDisposable
{
    void Write(ExportRow row);
    void Finish();
}

internal sealed class ExcelExportWriter : IExportWriter
{
    private readonly SpreadsheetDocument document;
    private readonly OpenXmlWriter writer;
    private readonly int columns;
    public ExcelExportWriter(string path, IReadOnlyList<string> headers)
    {
        columns = headers.Count;
        document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var workbook = document.AddWorkbookPart();
        workbook.Workbook = new Workbook();
        var sheet = workbook.AddNewPart<WorksheetPart>();
        workbook.Workbook.AppendChild(new Sheets()).Append(new Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = "Export" });
        workbook.Workbook.Save();
        writer = OpenXmlWriter.Create(sheet);
        writer.WriteStartElement(new Worksheet());
        writer.WriteStartElement(new SheetData());
        Write(new ExportRow(headers));
    }
    public void Write(ExportRow row)
    {
        if (row.Cells.Count != columns) throw new InvalidOperationException("Provider returned inconsistent columns.");
        writer.WriteStartElement(new Row());
        foreach (var value in row.Cells)
        {
            if (value.Length > 32767) throw new ExportRejectedException("A value exceeds Excel's text-cell limit.");
            // Text-only inline strings, never formulas, even if starting with =, +, -, or @.
            writer.WriteElement(new Cell { DataType = CellValues.InlineString, InlineString = new InlineString(new Text(value) { Space = SpaceProcessingModeValues.Preserve }) });
        }
        writer.WriteEndElement();
    }
    public void Finish()
    {
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.Close();
    }
    public void Dispose() { writer.Dispose(); document.Dispose(); }
}

internal sealed class PdfExportWriter : IExportWriter
{
    private readonly PdfDocument document = new();
    private readonly string path;
    private readonly IReadOnlyList<string> headers;
    private readonly XFont font;
    private XGraphics? graphics;
    private double y;
    private int rowNumber;
    private const double Margin = 36, LineHeight = 14;
    private const double MaxLineWidth = 510;
    public PdfExportWriter(string path, IReadOnlyList<string> headers, string fontFamily)
    {
        this.path = path; this.headers = headers;
        font = new XFont(fontFamily, 10, XFontStyleEx.Regular);
        NewPage();
    }
    private void NewPage()
    {
        graphics?.Dispose();
        var page = document.AddPage();
        page.Size = PdfSharp.PageSize.A4;
        graphics = XGraphics.FromPdfPage(page);
        y = Margin;
    }
    private void Draw(string value)
    {
        if (y > 795) NewPage();
        graphics!.DrawString(value, font, XBrushes.Black, new XPoint(Margin, y));
        y += LineHeight;
    }
    private void Wrap(string value)
    {
        foreach (var line in value.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (line.Length == 0) { Draw(""); continue; }
            // Break at grapheme boundaries so all input is rendered, including long unbroken values.
            var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(line);
            var buffer = new System.Text.StringBuilder();
            while (enumerator.MoveNext())
            {
                string grapheme = enumerator.GetTextElement();
                if (buffer.Length > 0 && graphics!.MeasureString(buffer.ToString() + grapheme, font).Width > MaxLineWidth)
                {
                    Draw(buffer.ToString()); buffer.Clear();
                }
                buffer.Append(grapheme);
            }
            Draw(buffer.ToString());
        }
    }
    public void Write(ExportRow row)
    {
        if (row.Cells.Count != headers.Count) throw new InvalidOperationException("Provider returned inconsistent columns.");
        Draw($"Row {++rowNumber}");
        for (int i = 0; i < headers.Count; i++) Wrap(headers[i] + ": " + row.Cells[i]);
        Draw("");
    }
    public void Finish() { graphics?.Dispose(); graphics = null; document.Save(path); }
    public void Dispose() { graphics?.Dispose(); document.Dispose(); }
}
