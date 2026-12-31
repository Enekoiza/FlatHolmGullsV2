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

    /// <summary>A workbook whose sheet uses a relationship id that workbook.xml.rels does not define.</summary>
    public static byte[] WithUnknownSheetRelationship() =>
        Create(_ => { }, archive =>
        {
            const string workbookPath = "xl/workbook.xml";
            string xml;
            using (var reader = new StreamReader(archive.GetEntry(workbookPath)!.Open()))
            {
                xml = reader.ReadToEnd();
            }

            ReplaceEntry(archive, workbookPath, xml.Replace("r:id=\"", "r:id=\"missing-", StringComparison.Ordinal));
        });

    /// <summary>A workbook whose hyperlink uses a relationship id that the sheet's rels do not define.</summary>
    public static byte[] WithUnknownHyperlinkRelationship() =>
        Create(
            sheet => sheet.Cell(1, 1).SetHyperlink(new XLHyperlink("https://example.test/")),
            archive => archive.GetEntry("xl/worksheets/_rels/sheet1.xml.rels")!.Delete());

    private static byte[] Create(Action<IXLWorksheet> arrange, Action<ZipArchive> damage)
    {
        using var stream = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Template");
            sheet.Cell(1, 1).Value = "Colour Ring Code";
            arrange(sheet);
            workbook.SaveAs(stream);
        }

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            damage(archive);
        }

        return stream.ToArray();
    }

    private static void ReplaceEntry(ZipArchive archive, string path, string content)
    {
        archive.GetEntry(path)?.Delete();
        using var writer = new StreamWriter(archive.CreateEntry(path).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
