using System.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;

namespace EPMS.Web.Reports;

/// <summary>
/// Employee Performance Contract XtraReport (v2.0 Phase 2 PDF path; download via
/// GET /api/v1/reports/pdf/employee-contract). Code-built bands mirroring
/// <see cref="UnitScorecardReport"/> so no .repx designer file is required. The identity/score
/// lines are supplied by the API controller from the employee's latest finalized snapshot.
/// </summary>
public class EmployeePerformanceContractReport : XtraReport
{
    public EmployeePerformanceContractReport(string employeeName, string employeeCode, string periodLabel, string scoreSummary, string finalRating)
    {
        var header = new ReportHeaderBand { HeightF = 120f, Name = "ReportHeader" };
        header.Controls.Add(new XRLabel
        {
            Text = "EPSS — Employee Performance Contract",
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            LocationF = new PointF(0f, 6f),
            SizeF = new SizeF(650f, 30f)
        });
        header.Controls.Add(new XRLabel
        {
            Text = $"Employee: {employeeName}  ({employeeCode})",
            Font = new Font("Segoe UI", 11f),
            LocationF = new PointF(0f, 42f),
            SizeF = new SizeF(650f, 22f)
        });
        header.Controls.Add(new XRLabel
        {
            Text = $"Period: {periodLabel}   ·   Final rating: {finalRating}",
            Font = new Font("Segoe UI", 11f),
            LocationF = new PointF(0f, 66f),
            SizeF = new SizeF(650f, 22f)
        });
        header.Controls.Add(new XRLabel
        {
            Text = scoreSummary,
            Font = new Font("Segoe UI", 10f),
            LocationF = new PointF(0f, 90f),
            SizeF = new SizeF(650f, 22f)
        });
        Bands.Add(header);

        var detail = new DetailBand { HeightF = 110f, Name = "Detail" };
        detail.Controls.Add(new XRLabel
        {
            Text = "This contract is generated from the employee's finalized scorecard snapshot for the period. "
                 + "KPI-level targets, actuals, evidence references and score formulation are retained in the "
                 + "system of record (SnapshotKpiLine) and in the signed PDF copy issued to the employee and manager.",
            Font = new Font("Segoe UI", 10f),
            LocationF = new PointF(0f, 4f),
            SizeF = new SizeF(650f, 60f)
        });
        detail.Controls.Add(new XRLabel
        {
            Text = "Employee signature: ______________________    Manager signature: ______________________    Date: ______________",
            Font = new Font("Segoe UI", 10f),
            LocationF = new PointF(0f, 76f),
            SizeF = new SizeF(650f, 22f)
        });
        Bands.Add(detail);

        var footer = new PageFooterBand { HeightF = 25f, Name = "PageFooter" };
        footer.Controls.Add(new XRPageInfo
        {
            PageInfo = PageInfo.NumberOfTotal,
            Font = new Font("Segoe UI", 9f),
            LocationF = new PointF(0f, 2f),
            SizeF = new SizeF(650f, 18f),
            TextAlignment = TextAlignment.TopRight
        });
        Bands.Add(footer);
    }
}
