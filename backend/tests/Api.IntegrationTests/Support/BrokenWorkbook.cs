namespace Api.IntegrationTests.Support;

using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;

public static class BrokenWorkbook
{
    /// <summary>A valid workbook whose first sheet references a drawing that is not in the package.</summary>
    public static byte[] WithMissingPart()
    {
        using var stream = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            workbook.AddWorksheet("Template").Cell(1, 1).Value = "Colour Ring Code";
            workbook.SaveAs(stream);
        }

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            const string relsPath = "xl/worksheets/_rels/sheet1.xml.rels";
            archive.GetEntry(relsPath)?.Delete();
            using var writer = new StreamWriter(archive.CreateEntry(relsPath).Open(), new UTF8Encoding(false));
            writer.Write(
                """<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId99" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing" Target="../drawings/drawing1.xml"/></Relationships>""");
        }

        return stream.ToArray();
    }
}
