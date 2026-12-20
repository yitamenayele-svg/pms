import * as XLSX from 'xlsx';
import jsPDF from 'jspdf';
import autoTable from 'jspdf-autotable';
import {
  EXECUTIVE_DATASETS,
  OVERDUE_DELIVERABLES,
  PLANNING_CYCLES,
  SCORECARD_SNAPSHOTS,
  STRATEGIC_RISKS,
} from '../data/epmsData';
import {
  HIERARCHY_TIERS,
  INITIAL_GOAL_ALIGNMENT_NODES,
  type CascadedGoalNode,
} from '../data/goalAlignmentData';
import type { ExecutiveDataset, PerspectiveQuarterPoint, PlanningCycle } from '../types/epms';
import {
  getKpiInspectionDetail,
  type KpiCatalogueRecord,
} from '../data/epmsViewsData';

export interface PerspectiveQuarterComment {
  id: string;
  quarter: string;
  perspective: string;
  author: string;
  note: string;
  correctiveAction?: string;
  createdAt: string;
}

function drawVectorPerspectiveTrendChart(
  doc: jsPDF,
  history: PerspectiveQuarterPoint[],
  x: number,
  y: number,
  width: number,
  height: number,
  title: string
) {
  if (!history.length) return;
  const padL = 36;
  const padR = 16;
  const padT = 26;
  const padB = 34;
  const plotX = x + padL;
  const plotY = y + padT;
  const plotW = width - padL - padR;
  const plotH = height - padT - padB;

  doc.setDrawColor(226, 232, 240);
  doc.setFillColor(248, 250, 252);
  doc.roundedRect(x, y, width, height, 6, 6, 'FD');

  doc.setTextColor(15, 23, 42);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(9.5);
  doc.text(title, x + 12, y + 15);

  const minY = 65;
  const maxY = 100;
  const yTicks = [65, 75, 85, 95, 100];
  doc.setFont('helvetica', 'normal');
  doc.setFontSize(7.5);

  for (const val of yTicks) {
    const py = plotY + plotH - ((val - minY) / (maxY - minY)) * plotH;
    doc.setDrawColor(226, 232, 240);
    doc.line(plotX, py, plotX + plotW, py);
    doc.setTextColor(100, 116, 139);
    doc.text(`${val}%`, plotX - 6, py + 2.5, { align: 'right' });
  }

  const xStep = history.length > 1 ? plotW / (history.length - 1) : 0;
  history.forEach((pt, idx) => {
    const px = plotX + (history.length > 1 ? idx * xStep : plotW / 2);
    doc.setTextColor(71, 85, 105);
    doc.text(pt.quarter, px, plotY + plotH + 12, { align: 'center' });
  });

  const series: Array<{
    key: 'financial' | 'customer' | 'internalProcess' | 'learningGrowth' | 'target';
    label: string;
    rgb: [number, number, number];
    dashed?: boolean;
  }> = [
    { key: 'financial', label: 'Financial', rgb: [22, 163, 74] },
    { key: 'customer', label: 'Customer', rgb: [2, 132, 199] },
    { key: 'internalProcess', label: 'Internal Business Processes', rgb: [124, 58, 237] },
    { key: 'learningGrowth', label: 'Learning and Growth', rgb: [217, 119, 6] },
    { key: 'target', label: 'Policy Target', rgb: [100, 116, 139], dashed: true },
  ];

  for (const s of series) {
    doc.setDrawColor(s.rgb[0], s.rgb[1], s.rgb[2]);
    doc.setLineWidth(s.dashed ? 1.0 : 1.8);
    if (s.dashed) doc.setLineDashPattern([3, 3], 0);
    else doc.setLineDashPattern([], 0);

    for (let i = 0; i < history.length - 1; i++) {
      const x1 = plotX + i * xStep;
      const x2 = plotX + (i + 1) * xStep;
      const v1 = Math.min(maxY, Math.max(minY, history[i][s.key]));
      const v2 = Math.min(maxY, Math.max(minY, history[i + 1][s.key]));
      const y1 = plotY + plotH - ((v1 - minY) / (maxY - minY)) * plotH;
      const y2 = plotY + plotH - ((v2 - minY) / (maxY - minY)) * plotH;
      doc.line(x1, y1, x2, y2);
    }

    if (!s.dashed) {
      doc.setFillColor(s.rgb[0], s.rgb[1], s.rgb[2]);
      history.forEach((pt, idx) => {
        const px = plotX + (history.length > 1 ? idx * xStep : plotW / 2);
        const v = Math.min(maxY, Math.max(minY, pt[s.key]));
        const py = plotY + plotH - ((v - minY) / (maxY - minY)) * plotH;
        doc.circle(px, py, 2.2, 'F');
      });
    }
  }
  doc.setLineDashPattern([], 0);
  doc.setLineWidth(0.5);

  // Compact bottom legend
  let lx = plotX;
  const ly = plotY + plotH + 25;
  doc.setFontSize(7.5);
  for (const s of series) {
    doc.setFillColor(s.rgb[0], s.rgb[1], s.rgb[2]);
    doc.rect(lx, ly - 5, 8, 4, 'F');
    doc.setTextColor(51, 65, 85);
    doc.text(s.label, lx + 11, ly - 1.5);
    lx += doc.getTextWidth(s.label) + 26;
  }
}

export type ExecutiveReportScope = 'full' | 'scorecard' | 'cascade';

export interface ExportReportPayload {
  scope: ExecutiveReportScope;
  cycle?: PlanningCycle;
  periodLabel?: string;
  dataset?: ExecutiveDataset;
  cascadeNodes?: CascadedGoalNode[];
}

function resolvePayload(input: ExportReportPayload) {
  const cycle = input.cycle ?? PLANNING_CYCLES[0];
  const dataset = input.dataset ?? EXECUTIVE_DATASETS[`${cycle.id}:ALL`] ?? EXECUTIVE_DATASETS['cyc-2026:ALL'];
  const cascadeNodes = input.cascadeNodes ?? INITIAL_GOAL_ALIGNMENT_NODES;
  const periodLabel = input.periodLabel ?? 'All Periods in Cycle';
  return { cycle, dataset, cascadeNodes, periodLabel };
}

function autoFitColumns(rows: Record<string, string | number>[]) {
  if (!rows.length) return [];
  const keys = Object.keys(rows[0]);
  return keys.map((key) => {
    const maxLen = rows.reduce((max, row) => {
      const val = row[key] == null ? '' : String(row[key]);
      return Math.max(max, val.length);
    }, key.length);
    return { wch: Math.min(48, Math.max(12, maxLen + 3)) };
  });
}

function appendSheet(
  wb: XLSX.WorkBook,
  sheetName: string,
  rows: Record<string, string | number>[]
) {
  const safeRows = rows.length ? rows : [{ Note: 'No records available for selected filter' }];
  const ws = XLSX.utils.json_to_sheet(safeRows);
  ws['!cols'] = autoFitColumns(safeRows);
  XLSX.utils.book_append_sheet(wb, ws, sheetName.slice(0, 31));
}

export function exportExecutiveExcel(input: ExportReportPayload): string {
  const { cycle, dataset, cascadeNodes, periodLabel } = resolvePayload(input);
  const wb = XLSX.utils.book_new();
  const timestamp = new Date().toISOString().slice(0, 10);

  if (input.scope === 'full' || input.scope === 'scorecard') {
    appendSheet(wb, 'Executive Summary', [
      { Metric: 'Planning Cycle', Value: `${cycle.code} — ${cycle.label}`, Benchmark: cycle.status },
      { Metric: 'Reporting Period', Value: periodLabel, Benchmark: `${cycle.startDate} to ${cycle.endDate}` },
      { Metric: 'Overall Balanced Scorecard Score (%)', Value: Number(dataset.overallScore.toFixed(2)), Benchmark: 'Target 85.0%' },
      { Metric: 'Snapshot Mean Score (%)', Value: Number(dataset.snapshotMeanScore.toFixed(2)), Benchmark: 'Weighted Finalized' },
      { Metric: 'Plan Execution Rate (%)', Value: Number(dataset.planExecutionPct.toFixed(1)), Benchmark: 'Active Initiatives & KPIs' },
      { Metric: 'Total Strategic Objectives', Value: dataset.totalObjectives, Benchmark: 'Across 4 BSC Perspectives' },
      { Metric: 'Total KPI Lines', Value: dataset.totalKpis, Benchmark: `${dataset.achievedCount} Achieved / ${dataset.partialCount} Partial / ${dataset.unachievedCount} Critical` },
      { Metric: 'Workflow Approvals', Value: `${dataset.approvals.approved} Approved`, Benchmark: `${dataset.approvals.pending} Pending · ${dataset.approvals.returned} Returned` },
    ]);

    appendSheet(
      wb,
      'Perspective Metrics',
      dataset.perspectives.map((p) => ({
        Code: p.code,
        Perspective: p.name,
        WeightPct: p.weightPct,
        CurrentScorePct: Number(p.avgScore.toFixed(1)),
        TargetScorePct: p.targetScore,
        VariancePts: Number((p.avgScore - p.targetScore).toFixed(1)),
        KpiLines: p.kpiLines,
        YoYTrendDelta: `${p.trendDelta >= 0 ? '+' : ''}${p.trendDelta.toFixed(1)}`,
      }))
    );

    appendSheet(
      wb,
      'Quarterly Perspective Trend',
      dataset.perspectiveQuarterlyHistory.map((q) => ({
        Quarter: q.quarter,
        CustomerHealthImpactPct: q.customer,
        InternalSupplyProcessPct: q.internalProcess,
        FinancialStewardshipPct: q.financial,
        LearningDigitalGrowthPct: q.learningGrowth,
        PolicyTargetPct: q.target,
        EnterpriseCompositePct: q.composite,
      }))
    );

    appendSheet(
      wb,
      'Unit Scorecards',
      dataset.departments.map((d) => ({
        UnitCode: d.unitCode,
        OrganizationalUnit: d.department,
        FinalScorePct: Number(d.avgScore.toFixed(1)),
        CompletenessPct: d.completenessPct,
        KPIsAchieved: d.kpisAchieved,
        KPIsTotal: d.kpisTotal,
        RatingOutOf5: Number(d.rating.toFixed(1)),
      }))
    );

    appendSheet(
      wb,
      'Risks & Snapshots',
      STRATEGIC_RISKS.map((r) => ({
        RecordType: 'STRATEGIC_RISK',
        Code: r.code,
        Title: r.title,
        PerspectiveOrScope: r.perspective,
        OwnerUnit: r.ownerUnit,
        ScoreOrExposure: r.exposureScore,
        Status: `${r.severity} (${r.status})`,
      })).concat(
        SCORECARD_SNAPSHOTS.map((s) => ({
          RecordType: 'SNAPSHOT',
          Code: s.subjectCode,
          Title: s.subjectName,
          PerspectiveOrScope: `${s.subjectType} · ${s.periodLabel}`,
          OwnerUnit: s.cycleLabel,
          ScoreOrExposure: s.finalScore,
          Status: `${s.completenessPct}% Verified (${s.sha256Prefix})`,
        }))
      )
    );
  }

  if (input.scope === 'full' || input.scope === 'cascade') {
    appendSheet(
      wb,
      'Tier Alignment Summary',
      HIERARCHY_TIERS.map((tier) => {
        const tNodes = cascadeNodes.filter((n) => n.tier === tier.id);
        const avg = tNodes.length
          ? tNodes.reduce((s, n) => s + n.scorePct, 0) / tNodes.length
          : 0;
        const approved = tNodes.filter((n) => n.approvalStatus === 'APPROVED').length;
        return {
          Step: tier.step,
          Tier: tier.label,
          Role: tier.roleTitle,
          CascadeOrigin: tier.cascadeSummary,
          ObjectivesCount: tNodes.length,
          ApprovedCount: approved,
          AverageScorePct: Number(avg.toFixed(1)),
        };
      })
    );

    appendSheet(
      wb,
      'Cascaded Metrics Matrix',
      cascadeNodes.map((n) => ({
        Code: n.code,
        Tier: HIERARCHY_TIERS.find((t) => t.id === n.tier)?.label ?? n.tier,
        Perspective: n.perspective,
        ObjectiveStatement: n.title,
        Target: n.targetExample,
        Actual: n.actualExample,
        ScorePct: Number(n.scorePct.toFixed(1)),
        WeightPct: n.weightPct,
        LinkedCompanyMeasure: n.linkedCompanyMeasure,
        OwnerUnit: n.ownerUnit,
        OwnerPerson: n.ownerPerson,
        SupportRationale: n.supportRationale,
        Status: n.approvalStatus,
      }))
    );
  }

  const filePrefix =
    input.scope === 'cascade'
      ? 'EPMS_Cascaded_Goal_Alignment'
      : input.scope === 'scorecard'
      ? `EPMS_Balanced_Scorecard_${cycle.code}`
      : `EPMS_Executive_BSC_And_Cascade_${cycle.code}`;
  const filename = `${filePrefix}_${timestamp}.xlsx`;
  XLSX.writeFile(wb, filename);
  return filename;
}

export function exportExecutivePdf(input: ExportReportPayload): string {
  const { cycle, dataset, cascadeNodes, periodLabel } = resolvePayload(input);
  const doc = new jsPDF({ orientation: 'landscape', unit: 'pt', format: 'a4' });
  const pageWidth = doc.internal.pageSize.getWidth();
  const timestamp = new Date().toISOString().slice(0, 10);

  const reportTitle =
    input.scope === 'cascade'
      ? 'Cascaded Metrics & 6-Tier Goal Alignment Report'
      : input.scope === 'scorecard'
      ? 'Executive Balanced Scorecard Report'
      : 'Executive Balanced Scorecard & Cascaded Metrics Report';

  // Header Banner
  doc.setFillColor(22, 163, 74); // #16a34a Emerald
  doc.rect(0, 0, pageWidth, 62, 'F');
  doc.setTextColor(255, 255, 255);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(16);
  doc.text(`EPMS — ${reportTitle}`, 34, 28);
  doc.setFont('helvetica', 'normal');
  doc.setFontSize(9.5);
  doc.text(
    `Cycle: ${cycle.code} (${cycle.label})  |  Scope: ${periodLabel}  |  Generated: ${new Date().toLocaleString()}`,
    34,
    47
  );

  let cursorY = 82;

  if (input.scope === 'full' || input.scope === 'scorecard') {
    doc.setTextColor(15, 23, 42);
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(11.5);
    doc.text('1. Executive Balanced Scorecard Overview', 34, cursorY);

    autoTable(doc, {
      startY: cursorY + 8,
      margin: { left: 34, right: 34 },
      theme: 'grid',
      headStyles: { fillColor: [21, 128, 61], textColor: 255, fontSize: 8.5 },
      bodyStyles: { fontSize: 8.5, textColor: [30, 41, 59] },
      head: [['Overall Score', 'Snapshot Mean', 'Execution Rate', 'Objectives', 'KPIs Achieved', 'Critical Lags', 'Pending Sign-Offs']],
      body: [[
        `${dataset.overallScore.toFixed(2)}% (+${dataset.scoreDelta.toFixed(1)} pts)`,
        `${dataset.snapshotMeanScore.toFixed(2)}%`,
        `${dataset.planExecutionPct.toFixed(1)}%`,
        `${dataset.totalObjectives} (4 Perspectives)`,
        `${dataset.achievedCount} / ${dataset.totalKpis}`,
        `${dataset.unachievedCount} (${OVERDUE_DELIVERABLES.length} overdue)`,
        `${dataset.approvals.pending} pending`,
      ]],
    });

    const afterKpiY = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 18;
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(11.5);
    doc.text('2. Perspective Performance & Quarterly Historical Progression', 34, afterKpiY);

    autoTable(doc, {
      startY: afterKpiY + 8,
      margin: { left: 34, right: 34 },
      theme: 'striped',
      headStyles: { fillColor: [15, 23, 42], textColor: 255, fontSize: 8.5 },
      bodyStyles: { fontSize: 8.5, textColor: [30, 41, 59] },
      head: [['Quarter', 'Customer & Health', 'Internal Process', 'Financial Stewardship', 'Learning & Growth', 'Policy Target', 'Enterprise Composite']],
      body: dataset.perspectiveQuarterlyHistory.map((q) => [
        q.quarter,
        `${q.customer.toFixed(1)}%`,
        `${q.internalProcess.toFixed(1)}%`,
        `${q.financial.toFixed(1)}%`,
        `${q.learningGrowth.toFixed(1)}%`,
        `${q.target.toFixed(1)}%`,
        `${q.composite.toFixed(1)}%`,
      ]),
    });

    let afterPerspY = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 14;
    if (afterPerspY + 165 < doc.internal.pageSize.getHeight() - 36) {
      drawVectorPerspectiveTrendChart(
        doc,
        dataset.perspectiveQuarterlyHistory,
        34,
        afterPerspY,
        pageWidth - 68,
        155,
        'Visual Trend: Balanced Scorecard Perspectives Quarterly Progression (%)'
      );
      afterPerspY += 174;
    } else {
      doc.addPage();
      drawVectorPerspectiveTrendChart(
        doc,
        dataset.perspectiveQuarterlyHistory,
        34,
        40,
        pageWidth - 68,
        165,
        'Visual Trend: Balanced Scorecard Perspectives Quarterly Progression (%)'
      );
      afterPerspY = 224;
    }
    if (afterPerspY > doc.internal.pageSize.getHeight() - 95) {
      doc.addPage();
      afterPerspY = 42;
    }
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(11.5);
    doc.text('3. Organizational Unit & Hub Standings', 34, afterPerspY);

    autoTable(doc, {
      startY: afterPerspY + 8,
      margin: { left: 34, right: 34 },
      theme: 'grid',
      headStyles: { fillColor: [22, 163, 74], textColor: 255, fontSize: 8.5 },
      bodyStyles: { fontSize: 8.5, textColor: [30, 41, 59] },
      head: [['Unit Code', 'Directorate / Regional Hub', 'Final Score %', 'Completeness', 'KPIs Achieved', 'Rating']],
      body: dataset.departments.map((d) => [
        d.unitCode,
        d.department,
        `${d.avgScore.toFixed(1)}%`,
        `${d.completenessPct}%`,
        `${d.kpisAchieved} / ${d.kpisTotal}`,
        `${d.rating.toFixed(1)} / 5.0`,
      ]),
    });

    if (input.scope === 'full') {
      doc.addPage();
      cursorY = 36;
    }
  }

  if (input.scope === 'full' || input.scope === 'cascade') {
    doc.setTextColor(15, 23, 42);
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(11.5);
    doc.text(
      input.scope === 'full'
        ? '4. Hierarchical Goal Alignment Plan (Company → DG → DDG → ICT Department → Network Team → Individual)'
        : '1. Hierarchical Goal Alignment Summary Across 6 Tiers',
      34,
      cursorY
    );

    autoTable(doc, {
      startY: cursorY + 8,
      margin: { left: 34, right: 34 },
      theme: 'grid',
      headStyles: { fillColor: [21, 128, 61], textColor: 255, fontSize: 8.5 },
      bodyStyles: { fontSize: 8.5, textColor: [30, 41, 59] },
      head: [['Step', 'Hierarchy Tier', 'Governance Role', 'Objectives', 'Avg Score %', 'Cascade Origin']],
      body: HIERARCHY_TIERS.map((tier) => {
        const tNodes = cascadeNodes.filter((n) => n.tier === tier.id);
        const avg = tNodes.length
          ? tNodes.reduce((s, n) => s + n.scorePct, 0) / tNodes.length
          : 0;
        return [
          `0${tier.step}`,
          tier.label,
          tier.roleTitle,
          String(tNodes.length),
          `${avg.toFixed(1)}%`,
          tier.cascadeSummary,
        ];
      }),
    });

    const afterTierY = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 16;
    doc.setFont('helvetica', 'bold');
    doc.setFontSize(11.5);
    doc.text('Cascaded Metrics & Strategic Alignment Register', 34, afterTierY);

    autoTable(doc, {
      startY: afterTierY + 8,
      margin: { left: 34, right: 34 },
      tableWidth: pageWidth - 68,
      theme: 'striped',
      styles: { overflow: 'linebreak', cellPadding: 3, fontSize: 7.4 },
      headStyles: { fillColor: [15, 23, 42], textColor: 255, fontSize: 7.6 },
      bodyStyles: { fontSize: 7.4, textColor: [30, 41, 59] },
      columnStyles: {
        3: { cellWidth: 175 },
        4: { cellWidth: 105 },
        7: { halign: 'right' },
        8: { halign: 'right' },
      },
      head: [['Code', 'Tier', 'Perspective', 'Objective Statement', 'Linked Measure', 'Target', 'Actual', 'Score', 'Wt %', 'Status']],
      body: cascadeNodes.map((n) => [
        n.code,
        HIERARCHY_TIERS.find((t) => t.id === n.tier)?.shortLabel ?? n.tier,
        n.perspective,
        n.title,
        n.linkedCompanyMeasure,
        n.targetExample,
        n.actualExample,
        `${n.scorePct.toFixed(1)}%`,
        `${n.weightPct}%`,
        n.approvalStatus,
      ]),
    });
  }

  // Footer page numbering
  const pageCount = doc.getNumberOfPages();
  for (let i = 1; i <= pageCount; i++) {
    doc.setPage(i);
    doc.setFontSize(8);
    doc.setTextColor(100, 116, 139);
    doc.text(
      `EPMS Enterprise Performance Management · Confidential Executive Briefing`,
      34,
      doc.internal.pageSize.getHeight() - 18
    );
    doc.text(
      `Page ${i} of ${pageCount}`,
      pageWidth - 78,
      doc.internal.pageSize.getHeight() - 18
    );
  }

  const filePrefix =
    input.scope === 'cascade'
      ? 'EPMS_Cascaded_Goal_Alignment'
      : input.scope === 'scorecard'
      ? `EPMS_Balanced_Scorecard_${cycle.code}`
      : `EPMS_Executive_BSC_And_Cascade_${cycle.code}`;
  const filename = `${filePrefix}_${timestamp}.pdf`;
  doc.save(filename);
  return filename;
}

export interface KpiMatrixPdfOptions {
  rows: KpiCatalogueRecord[];
  cycleCode: string;
  filterLabel?: string;
  companyName?: string;
  preparedBy?: string;
}

export function exportKpiMatrixPdf(opts: KpiMatrixPdfOptions): string {
  const doc = new jsPDF({ orientation: 'landscape', unit: 'pt', format: 'a4' });
  const pageWidth = doc.internal.pageSize.getWidth();
  const pageHeight = doc.internal.pageSize.getHeight();
  const now = new Date();
  const dateIso = now.toISOString().slice(0, 10);
  const formattedStamp = now.toLocaleString('en-US', {
    year: 'numeric',
    month: 'short',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  });
  const company = opts.companyName ?? 'Ethiopian Pharmaceuticals Supply Service (EPSS)';
  const preparedBy = opts.preparedBy ?? 'Yitamen Ayele (Director General)';

  // Branded Top Accent & Corporate Header Bar (DevExpress Document Viewer styling)
  doc.setFillColor(15, 23, 42); // Slate-900 top stripe
  doc.rect(0, 0, pageWidth, 8, 'F');
  doc.setFillColor(22, 163, 74); // #16a34a Emerald brand header
  doc.rect(0, 8, pageWidth, 64, 'F');

  // Monogram Brand Seal
  doc.setFillColor(255, 255, 255);
  doc.roundedRect(34, 19, 44, 42, 6, 6, 'F');
  doc.setTextColor(21, 128, 61);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(11.5);
  doc.text('EPMS', 56, 38, { align: 'center' });
  doc.setFontSize(6.5);
  doc.setTextColor(71, 85, 105);
  doc.text('BSC SUITE', 56, 51, { align: 'center' });

  // Company Branding & Report Title
  doc.setTextColor(255, 255, 255);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(9);
  doc.text(company.toUpperCase(), 90, 29);
  doc.setFontSize(15.5);
  doc.text('Executive KPI Matrix — Threshold & Accountability Report', 90, 48);
  doc.setFont('helvetica', 'normal');
  doc.setFontSize(8.5);
  doc.text(
    `Cycle: ${opts.cycleCode}   |   Filter: ${opts.filterLabel ?? 'All Thresholds'}   |   Owner View: ${preparedBy}`,
    90,
    62
  );

  // Right-Aligned Timestamp Header Box
  doc.setFillColor(21, 128, 61);
  doc.roundedRect(pageWidth - 216, 18, 182, 44, 5, 5, 'F');
  doc.setTextColor(220, 252, 231);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(7.5);
  doc.text('GENERATED TIMESTAMP', pageWidth - 206, 31);
  doc.setTextColor(255, 255, 255);
  doc.setFont('helvetica', 'normal');
  doc.setFontSize(8.5);
  doc.text(formattedStamp, pageWidth - 206, 44);
  doc.setFontSize(7.5);
  doc.text(`UTC: ${now.toISOString().slice(0, 19).replace('T', ' ')}Z`, pageWidth - 206, 56);

  // Threshold Summary Strip
  const total = opts.rows.length;
  const exceeding = opts.rows.filter((r) => r.scorePct >= 90).length;
  const onTrack = opts.rows.filter((r) => r.scorePct >= 80 && r.scorePct < 90).length;
  const watch = opts.rows.filter((r) => r.scorePct >= 70 && r.scorePct < 80).length;
  const critical = opts.rows.filter((r) => r.scorePct < 70).length;
  const totalW = opts.rows.reduce((s, r) => s + r.weightPct, 0);
  const weightedMean = totalW
    ? opts.rows.reduce((s, r) => s + r.scorePct * r.weightPct, 0) / totalW
    : 0;

  autoTable(doc, {
    startY: 86,
    margin: { left: 34, right: 34 },
    tableWidth: pageWidth - 68,
    theme: 'grid',
    headStyles: { fillColor: [241, 245, 249], textColor: [30, 41, 59], fontSize: 8, fontStyle: 'bold' },
    bodyStyles: { fontSize: 9, fontStyle: 'bold', textColor: [15, 23, 42] },
    head: [['Total KPIs', 'Exceeding (>=90%)', 'On Track (80-89.9%)', 'Watch (70-79.9%)', 'Critical (<70%)', 'Weighted Mean Score']],
    body: [[
      String(total),
      `${exceeding} KPI(s)`,
      `${onTrack} KPI(s)`,
      `${watch} KPI(s)`,
      `${critical} KPI(s)`,
      `${weightedMean.toFixed(1)}%`,
    ]],
  });

  const matrixStartY = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 14;
  doc.setTextColor(15, 23, 42);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(11);
  doc.text('DevExpress KPI Scorecard Matrix with Threshold Bands & Owner Accountability', 34, matrixStartY);

  autoTable(doc, {
    startY: matrixStartY + 8,
    margin: { left: 34, right: 34 },
    tableWidth: pageWidth - 68,
    theme: 'grid',
    styles: { overflow: 'linebreak', cellPadding: 4, fontSize: 7.5, lineColor: [208, 215, 222] },
    headStyles: { fillColor: [21, 128, 61], textColor: 255, fontSize: 7.8, fontStyle: 'bold' },
    bodyStyles: { textColor: [30, 41, 59] },
    columnStyles: {
      0: { cellWidth: 52, fontStyle: 'bold' },
      1: { cellWidth: 165 },
      2: { cellWidth: 100 },
      3: { cellWidth: 46 },
      4: { halign: 'right', cellWidth: 38 },
      5: { halign: 'right', cellWidth: 44 },
      6: { halign: 'right', cellWidth: 44 },
      7: { halign: 'right', cellWidth: 58, fontStyle: 'bold' },
      8: { cellWidth: 62 },
      9: { cellWidth: 95 },
    },
    head: [['Code', 'KPI Measure', 'Perspective', 'Obj.', 'Wt %', 'Target', 'Actual', 'Score / Band', 'Status', 'Primary Owner']],
    body: opts.rows.map((r) => {
      const bandLabel = r.scorePct >= 90 ? 'Exceeding' : r.scorePct >= 80 ? 'On Track' : r.scorePct >= 70 ? 'Watch' : 'Critical';
      const detail = getKpiInspectionDetail(r);
      const unitSuffix = r.unitMeasure === '%' ? '%' : ` ${r.unitMeasure}`;
      return [
        r.code,
        r.name,
        r.perspective,
        r.objectiveCode,
        `${r.weightPct}%`,
        `${r.target}${unitSuffix}`,
        `${r.actual}${unitSuffix}`,
        `${r.scorePct.toFixed(1)}% (${bandLabel})`,
        r.status.replace(/_/g, ' '),
        detail.ownerAccountability.primaryOwner,
      ];
    }),
    didParseCell: (data) => {
      if (data.section === 'body' && data.column.index === 7) {
        const row = opts.rows[data.row.index];
        if (!row) return;
        if (row.scorePct >= 90) {
          data.cell.styles.fillColor = [220, 252, 231];
          data.cell.styles.textColor = [21, 128, 61];
        } else if (row.scorePct >= 80) {
          data.cell.styles.fillColor = [204, 251, 241];
          data.cell.styles.textColor = [15, 118, 110];
        } else if (row.scorePct >= 70) {
          data.cell.styles.fillColor = [254, 243, 199];
          data.cell.styles.textColor = [180, 83, 9];
        } else {
          data.cell.styles.fillColor = [254, 226, 226];
          data.cell.styles.textColor = [185, 28, 28];
        }
      }
      if (data.section === 'body' && data.column.index === 8) {
        const row = opts.rows[data.row.index];
        if (!row) return;
        if (row.status === 'AT_RISK') {
          data.cell.styles.textColor = [180, 83, 9];
          data.cell.styles.fontStyle = 'bold';
        } else {
          data.cell.styles.textColor = [21, 128, 61];
          data.cell.styles.fontStyle = 'bold';
        }
      }
    },
  });

  // Branded Page Footer with Timestamp
  const pageCount = doc.getNumberOfPages();
  for (let i = 1; i <= pageCount; i++) {
    doc.setPage(i);
    doc.setDrawColor(226, 232, 240);
    doc.line(34, pageHeight - 30, pageWidth - 34, pageHeight - 30);
    doc.setFontSize(7.8);
    doc.setTextColor(100, 116, 139);
    doc.text(
      `${company} · DevExpress Executive KPI Matrix · Exported ${formattedStamp}`,
      34,
      pageHeight - 17
    );
    doc.text(`Page ${i} of ${pageCount}`, pageWidth - 82, pageHeight - 17);
  }

  const filename = `EPMS_Executive_KPI_Matrix_${opts.cycleCode}_${dateIso}.pdf`;
  doc.save(filename);
  return filename;
}

export function exportPerspectiveTrendPdf(opts: {
  cycleCode: string;
  history: PerspectiveQuarterPoint[];
  multiYearRows: Array<{
    perspective: string;
    y2016: number;
    y2017: number;
    y2018: number;
    yoyDelta: number;
  }>;
  comments: PerspectiveQuarterComment[];
  focusLabel?: string;
}): string {
  const doc = new jsPDF({ orientation: 'landscape', unit: 'pt', format: 'a4' });
  const pageWidth = doc.internal.pageSize.getWidth();
  const pageHeight = doc.internal.pageSize.getHeight();
  const dateIso = new Date().toISOString().slice(0, 10);

  // Branded Header
  doc.setFillColor(22, 163, 74);
  doc.rect(0, 0, pageWidth, 62, 'F');
  doc.setTextColor(255, 255, 255);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(15.5);
  doc.text('EPMS — Balanced Scorecard Perspective Historical Trend Report', 34, 28);
  doc.setFont('helvetica', 'normal');
  doc.setFontSize(9);
  doc.text(
    `Ethiopian Pharmaceuticals Supply Service (EPSS)  |  Cycle: ${opts.cycleCode}  |  Focus: ${opts.focusLabel ?? 'All 4 Perspectives'}  |  Exported: ${new Date().toLocaleString()}`,
    34,
    47
  );

  // Vector Line Chart
  drawVectorPerspectiveTrendChart(
    doc,
    opts.history,
    34,
    78,
    pageWidth - 68,
    190,
    `Quarterly Performance Progression — ${opts.focusLabel ?? 'All 4 Canonical BSC Perspectives'}`
  );

  // Multi-Year Comparison Table
  doc.setTextColor(15, 23, 42);
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(11);
  doc.text('1. Multi-Year Perspective Comparison (2016–2018 EFY)', 34, 290);

  autoTable(doc, {
    startY: 298,
    margin: { left: 34, right: 34 },
    theme: 'striped',
    headStyles: { fillColor: [15, 23, 42], textColor: 255, fontSize: 8.5 },
    bodyStyles: { fontSize: 8.5, textColor: [30, 41, 59] },
    head: [['BSC Perspective', '2016 EFY (%)', '2017 EFY (%)', '2018 EFY (%)', 'YoY Delta (pts)']],
    body: opts.multiYearRows.map((r) => [
      r.perspective,
      `${r.y2016.toFixed(1)}%`,
      `${r.y2017.toFixed(1)}%`,
      `${r.y2018.toFixed(1)}%`,
      `${r.yoyDelta >= 0 ? '+' : ''}${r.yoyDelta.toFixed(1)}`,
    ]),
  });

  // Quarter Variance Commentary Table
  const afterYoy = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 18;
  doc.setFont('helvetica', 'bold');
  doc.setFontSize(11);
  doc.text('2. Quarterly Variance Commentary & Corrective Actions', 34, afterYoy);

  autoTable(doc, {
    startY: afterYoy + 8,
    margin: { left: 34, right: 34 },
    theme: 'grid',
    headStyles: { fillColor: [21, 128, 61], textColor: 255, fontSize: 8.2 },
    bodyStyles: { fontSize: 8, textColor: [30, 41, 59] },
    head: [['Quarter', 'Perspective', 'Author', 'Variance Commentary', 'Corrective Action', 'Date']],
    body: opts.comments.length
      ? opts.comments.map((c) => [
          c.quarter,
          c.perspective,
          c.author,
          c.note,
          c.correctiveAction ?? '—',
          c.createdAt.slice(0, 10),
        ])
      : [['—', 'All Perspectives', '—', 'No quarterly variance commentary recorded yet.', '—', dateIso]],
  });

  const pages = doc.getNumberOfPages();
  for (let i = 1; i <= pages; i++) {
    doc.setPage(i);
    doc.setDrawColor(226, 232, 240);
    doc.line(34, pageHeight - 28, pageWidth - 34, pageHeight - 28);
    doc.setFontSize(7.8);
    doc.setTextColor(100, 116, 139);
    doc.text(
      `EPSS Executive Performance Management System · Perspective Trend Report · ${dateIso}`,
      34,
      pageHeight - 15
    );
    doc.text(`Page ${i} of ${pages}`, pageWidth - 82, pageHeight - 15);
  }

  const filename = `EPMS_Perspective_Trends_${opts.cycleCode}_${dateIso}.pdf`;
  doc.save(filename);
  return filename;
}


