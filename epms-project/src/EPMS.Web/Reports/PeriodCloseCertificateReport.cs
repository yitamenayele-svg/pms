using System.Drawing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;

namespace EPMS.Web.Reports;

/// <summary>
/// Period-Close Certificate XtraReport (v2.0 Phase 2 PDF path; download via
/// GET /api/v1/reports/pdf/period-close). Certifies that a fiscal period was consolidated,
/// finalized and snapshotted under the approved scoring rules (Spec §11), with hash-chain
/// reference lines supplied by the API controller from PeriodCloseRecord + latest audit seq.
/// </summary>
public class PeriodCloseCertificateReport : XtraReport
{
    public PeriodCloseCertificateReport(string periodLabel, string cycleLabel, string closeStatus, string closedBy, string closedAtUtc, string checklistSummary, string auditReference)
    {
        var header = new ReportHeaderBand { HeightF = 150f, Name = "ReportHeader" };
        header.Controls.Add(new XRLabel
        {
            Text = "EPSS — Period Close Certificate",
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            LocationF = new PointF(0f, 6f),
            SizeF = new SizeF(650f, 30f)
        });
        header.Controls.Add(new XRLabel
        {
            Text = $"Cycle: {cycleLabel}   ·   Period: {periodLabel}   ·   Status: {closeStatus}",
            Font = new Font("Segoe UI", 11f),
            LocationF = new PointF(0f, 44f),
            SizeF = new SizeF(650f, 22f)
        });
        header.Controls.Add(new XRLabel
        {
            Text = $"Closed by: {closedBy}   ·   Closed at (UTC): {closedAtUtc}",
            Font = new Font("Segoe UI", 11f),
            LocationF = new PointF(0f, 68f),
            SizeF = new SizeF(650f, 22f)
        });
        header.Controls.Add(new XRLabel
        {
            Text = checklistSummary,
            Font = new Font("Segoe UI", 10f),
            LocationF = new PointF(0f, 94f),
            SizeF = new SizeF(650f, 44f)
        });
        Bands.Add(header);

        var detail = new DetailBand { HeightF = 120f, Name = "Detail" };
        detail.Controls.Add(new XRLabel
        {
            Text = "This certificate attests that consolidation, calibration (where applicable), finalization and "
                 + "snapshotting for the period were executed under the approved BSC scoring rules and that the "
                 + "resulting snapshot set is immutable. Any restatement creates superseding actuals and a new "
                 + "snapshot version; this certificate remains bound to the version it was issued for.",
            Font = new Font("Segoe UI", 10f),
            LocationF = new PointF(0f, 4f),
            SizeF = new SizeF(650f, 70f)
        });
        detail.Controls.Add(new XRLabel
        {
            Text = auditReference,
            Font = new Font("Segoe UI", 9f),
            LocationF = new PointF(0f, 82f),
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
