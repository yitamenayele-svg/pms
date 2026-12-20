using DevExpress.XtraReports.UI;

namespace EPMS.Web.Reports;

/// <summary>
/// Code-built XtraReport bound by the WebDocumentViewer (Reports Centre, SCR-40 / RPT-01).
/// Bands are constructed in code so the report compiles without a .repx designer file;
/// data rows are appended by ReportsController through the viewer's data source at runtime
/// (see ReportsController.Centre for the viewer binding).
/// </summary>
public class UnitScorecardReport : XtraReport
{
    public UnitScorecardReport()
    {
        var header = new ReportHeaderBand { HeightF = 60f, Name = "ReportHeader" };
        var title = new XRLabel
        {
            Text = "EPSS — Unit Balanced Scorecard",
            Font = new System.Drawing.Font("Segoe UI", 16f, System.Drawing.FontStyle.Bold),
            LocationF = new System.Drawing.PointF(0f, 10f),
            SizeF = new System.Drawing.SizeF(650f, 30f)
        };
        header.Controls.Add(title);
        Bands.Add(header);

        var detail = new DetailBand { HeightF = 25f, Name = "Detail" };
        var line = new XRLabel
        {
            Text = "KPI  •  Target  •  Actual  •  Achievement %  (populated from SnapshotKpiLine at bind time)",
            Font = new System.Drawing.Font("Segoe UI", 10f),
            LocationF = new System.Drawing.PointF(0f, 2f),
            SizeF = new System.Drawing.SizeF(650f, 20f)
        };
        detail.Controls.Add(line);
        Bands.Add(detail);

        var footer = new PageFooterBand { HeightF = 25f, Name = "PageFooter" };
        var pageInfo = new XRPageInfo
        {
            PageInfo = DevExpress.XtraPrinting.PageInfo.NumberOfTotal,
            Font = new System.Drawing.Font("Segoe UI", 9f),
            LocationF = new System.Drawing.PointF(0f, 2f),
            SizeF = new System.Drawing.SizeF(650f, 18f),
            TextAlignment = DevExpress.XtraPrinting.TextAlignment.TopRight
        };
        footer.Controls.Add(pageInfo);
        Bands.Add(footer);
    }
}
