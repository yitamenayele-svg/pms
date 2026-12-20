import React, { useState } from 'react';
import { CheckCircle2, Download, ShieldCheck } from 'lucide-react';
import {
  EXECUTIVE_DATASETS,
  FISCAL_PERIODS,
  PLANNING_CYCLES,
  SCORECARD_SNAPSHOTS,
  USER_PROFILE,
} from '../data/epmsData';
import {
  AUDIT_TRAIL_ENTRIES,
  CASCADE_LINKS,
  OPERATIONAL_TASKS,
} from '../data/epmsViewsData';
import {
  ComparisonBarChart,
  RadialScoreGauge,
} from '../components/charts/PerformanceCharts';
import { KpiMetricStrip, ModuleHeader } from '../components/ui/ModuleWorkspace';
import {
  DataTable,
  Panel,
  PrimaryButton,
  ScoreValue,
  SecondaryButton,
  StatusText,
  exportRowsToCsv,
} from '../components/ui/WorkspacePrimitives';

export function RoleDashboardsView({
  viewId,
  onNavigate,
}: {
  viewId: string;
  onNavigate: (id: string) => void;
}) {
  const baseDataset = EXECUTIVE_DATASETS['cyc-2026:ALL'];
  const [chainVerified, setChainVerified] = useState<'READY' | 'VALID'>('READY');

  if (viewId === 'dashboard-mine') {
    return (
      <div>
        <ModuleHeader
          title="My Performance Dashboard"
          subtitle={`Personal Balanced Scorecard contract, operational deliverables, and check-ins for ${USER_PROFILE.fullName}.`}
          actions={
            <>
              <PrimaryButton onClick={() => onNavigate('execution-actuals')}>
                Enter Actuals
              </PrimaryButton>
              <SecondaryButton onClick={() => onNavigate('scoring-employee')}>
                My Scorecard
              </SecondaryButton>
            </>
          }
        />

        <KpiMetricStrip
          items={[
            { label: 'Latest Final Score', value: '90.2%', note: 'Rating 4.5 / 5.0 · Q1 Snapshot', tone: 'emerald' },
            { label: 'Open Operational Tasks', value: 4, note: '2 due this week', tone: 'teal' },
            { label: 'Unread Alerts', value: 3, note: 'Approvals & evidence SLAs', tone: 'amber' },
            { label: '1:1 Check-ins Logged', value: 6, note: 'FY 2025/26 continuous log', tone: 'teal' },
          ]}
        />

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
          <Panel
            title="My Achievement Gauge"
            subtitle="Dual-track contract weight: 70% KPI results · 30% Competency"
            className="lg:col-span-5 flex flex-col items-center justify-center"
          >
            <RadialScoreGauge value={90.2} title="Personal Contract Score" max={120} />
          </Panel>

          <Panel
            title="My Active Deliverables"
            subtitle="Tasks linked directly to owned Balanced Scorecard KPIs"
            action={
              <button
                type="button"
                onClick={() => onNavigate('execution-tasks')}
                className="text-xs font-semibold text-[#16a34a] dark:text-emerald-400 hover:underline cursor-pointer"
              >
                Open Tasks Board →
              </button>
            }
            className="lg:col-span-7"
          >
            <DataTable
              rows={OPERATIONAL_TASKS}
              searchPlaceholder="Filter tasks…"
              columns={[
                { key: 'code', label: 'Code', width: '85px' },
                { key: 'title', label: 'Deliverable' },
                { key: 'priority', label: 'Priority', render: (t) => <StatusText status={t.priority} /> },
                { key: 'status', label: 'Status', render: (t) => <StatusText status={t.status} /> },
                { key: 'dueDate', label: 'Due Date' },
              ]}
            />
          </Panel>
        </div>
      </div>
    );
  }

  if (viewId === 'dashboard-manager') {
    return (
      <div>
        <ModuleHeader
          title="Manager Operations Dashboard"
          subtitle="Direct-report task velocity, department unit comparison, and evidence queue oversight."
          actions={
            <>
              <PrimaryButton onClick={() => onNavigate('execution-evidence')}>
                Verify Evidence
              </PrimaryButton>
              <SecondaryButton onClick={() => onNavigate('growth-checkins')}>
                1:1 Check-ins
              </SecondaryButton>
            </>
          }
        />

        <KpiMetricStrip
          items={[
            { label: 'Personnel in Scope', value: 194, note: 'Active directorate headcount', tone: 'teal' },
            { label: 'Top Unit Score', value: '93.4%', note: 'Addis Ababa Central Hub', tone: 'emerald' },
            { label: 'Pending Evidence', value: 2, note: 'Awaiting manager sign-off', tone: 'amber' },
            { label: 'Overdue Deliverables', value: 1, note: 'Cold-chain thermal audit', tone: 'red' },
          ]}
        />

        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <Panel title="Unit Score Standing" subtitle="Normalized score across reporting hubs">
            <ComparisonBarChart
              barColor="#16a34a"
              data={baseDataset.departments.map((d) => ({
                label: d.unitCode,
                value: d.avgScore,
                meta: `${d.kpisAchieved}/${d.kpisTotal} KPIs`,
              }))}
            />
          </Panel>
          <Panel title="Team Operational Deliverables" subtitle="Live execution progress across direct reports">
            <DataTable
              rows={OPERATIONAL_TASKS}
              exportFilename="Manager_Team_Tasks"
              columns={[
                { key: 'title', label: 'Deliverable' },
                { key: 'owner', label: 'Owner' },
                { key: 'progressPct', label: 'Progress', align: 'right', render: (t) => <ScoreValue value={t.progressPct} /> },
                { key: 'status', label: 'Status', render: (t) => <StatusText status={t.status} /> },
              ]}
            />
          </Panel>
        </div>
      </div>
    );
  }

  if (viewId === 'dashboard-branch') {
    return (
      <div>
        <ModuleHeader
          title="Branch & Hub Performance Dashboard"
          subtitle="Regional hub scorecard standings, perspective achievement, and cascading weight alignment."
          actions={
            <PrimaryButton onClick={() => onNavigate('cascading-workbench')}>
              Cascading Workbench
            </PrimaryButton>
          }
        />

        <KpiMetricStrip
          items={[
            { label: 'Regional Hubs Active', value: 19, note: 'Reporting under FY 2025/26', tone: 'teal' },
            { label: 'Leading Hub', value: '93.4%', note: 'Addis Ababa Central Hub', tone: 'emerald' },
            { label: 'Consolidation Readiness', value: '95.4%', note: 'Completeness gate score', tone: 'amber' },
            { label: 'Approved Cascades', value: 3, note: '2 pending reconciliation', tone: 'teal' },
          ]}
        />

        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <Panel title="Perspective Achievement" subtitle="Consolidated branch BSC attainment">
            <ComparisonBarChart
              barColor="#16a34a"
              data={baseDataset.perspectives.map((p) => ({
                label: p.name.split(' ')[0],
                value: p.avgScore,
              }))}
            />
          </Panel>
          <Panel title="Branch Cascading Links" subtitle="Parent-to-hub shared weight allocations">
            <DataTable
              rows={CASCADE_LINKS}
              exportFilename="Branch_Cascade_Links"
              columns={[
                { key: 'childUnit', label: 'Hub / Unit' },
                { key: 'cascadeMode', label: 'Mode' },
                { key: 'sharedWeightPct', label: 'Weight %', align: 'right' },
                { key: 'approvalStatus', label: 'Status', render: (c) => <StatusText status={c.approvalStatus} /> },
              ]}
            />
          </Panel>
        </div>
      </div>
    );
  }

  if (viewId === 'dashboard-planning') {
    return (
      <div>
        <ModuleHeader
          title="Planning Directorate Dashboard"
          subtitle="Strategic cycle governance, fiscal period locks, completeness gating, and enterprise roll-up."
          actions={
            <>
              <PrimaryButton onClick={() => onNavigate('cascading-completeness')}>
                Completeness Gate
              </PrimaryButton>
              <SecondaryButton onClick={() => onNavigate('cascading-reconciliation')}>
                Weight Reconciliation
              </SecondaryButton>
            </>
          }
        />

        <KpiMetricStrip
          items={[
            { label: 'Active Planning Cycles', value: PLANNING_CYCLES.filter((c) => c.status === 'ACTIVE').length, note: 'Annual + 5-Year Transformation', tone: 'teal' },
            { label: 'Enterprise Execution', value: '89.2%', note: '16 objectives · 54 KPIs', tone: 'emerald' },
            { label: 'Open Periods', value: FISCAL_PERIODS.filter((p) => !p.isLocked).length, note: 'Q1-26 locked · Q2-26 active', tone: 'amber' },
            { label: 'Snapshots Finalized', value: SCORECARD_SNAPSHOTS.length, note: '100% completeness verified', tone: 'teal' },
          ]}
        />

        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <Panel title="Planning Cycles Register">
            <DataTable
              rows={PLANNING_CYCLES}
              columns={[
                { key: 'code', label: 'Code' },
                { key: 'label', label: 'Cycle Label' },
                { key: 'type', label: 'Plan Level' },
                { key: 'status', label: 'Status', render: (c) => <StatusText status={c.status} /> },
              ]}
            />
          </Panel>
          <Panel title="Fiscal Measurement Periods">
            <DataTable
              rows={FISCAL_PERIODS}
              columns={[
                { key: 'code', label: 'Code' },
                { key: 'label', label: 'Period' },
                { key: 'startDate', label: 'Start' },
                {
                  key: 'isLocked',
                  label: 'Lock State',
                  render: (p) => <StatusText status={p.isLocked ? 'LOCKED' : 'OPEN'} />,
                },
              ]}
            />
          </Panel>
        </div>
      </div>
    );
  }

  return (
    <div>
      <ModuleHeader
        title="Internal Auditor Dashboard"
        subtitle="Cryptographic SHA-256 hash-chained score audit ledger, legal holds, and SIEM compliance export."
        actions={
          <>
            <PrimaryButton onClick={() => setChainVerified('VALID')}>
              <ShieldCheck className="w-3.5 h-3.5" />
              <span>Verify Hash Chain</span>
            </PrimaryButton>
            <SecondaryButton
              onClick={() =>
                exportRowsToCsv(
                  AUDIT_TRAIL_ENTRIES as unknown as Record<string, unknown>[],
                  'EPMS_SIEM_Audit_Export'
                )
              }
            >
              <Download className="w-3.5 h-3.5" />
              <span>Export Audit CSV</span>
            </SecondaryButton>
          </>
        }
      />

      <KpiMetricStrip
        items={[
          { label: 'Audit Ledger Entries', value: '1,482', note: 'Continuous append-only chain', tone: 'teal' },
          { label: 'Sealed Snapshots', value: SCORECARD_SNAPSHOTS.length, note: 'Immutable SHA-256 checksums', tone: 'emerald' },
          { label: 'Active Legal Holds', value: 2, note: 'Protected evidentiary records', tone: 'amber' },
          {
            label: 'Hash Chain Integrity',
            value: chainVerified === 'VALID' ? 'VERIFIED' : 'READY',
            note: chainVerified === 'VALID' ? '1,482 / 1,482 links continuous' : 'Click Verify Hash Chain above',
            tone: 'emerald',
          },
        ]}
      />

      {chainVerified === 'VALID' && (
        <div className="mb-4 p-3.5 rounded-xl border border-emerald-300 dark:border-emerald-800 bg-emerald-50/70 dark:bg-emerald-950/30 flex items-center gap-2.5 text-xs text-emerald-900 dark:text-emerald-200">
          <CheckCircle2 className="w-4 h-4 shrink-0 text-emerald-600 dark:text-emerald-400" />
          <span>
            SHA-256 cryptographic continuity verified across all 1,482 ledger blocks with zero tamper variance.
          </span>
        </div>
      )}

      <Panel title="Immutable Score Audit Trail" subtitle="Every score computation, snapshot seal, and restatement decision">
        <DataTable
          rows={AUDIT_TRAIL_ENTRIES}
          exportFilename="Score_Audit_Trail"
          columns={[
            { key: 'seq', label: 'Seq #', align: 'right', width: '80px' },
            { key: 'entityType', label: 'Entity' },
            { key: 'entityRef', label: 'Reference' },
            { key: 'eventType', label: 'Event', render: (a) => <StatusText status={a.eventType} /> },
            { key: 'scoreDelta', label: 'Score / Delta', align: 'right' },
            { key: 'actor', label: 'Actor' },
            { key: 'sha256', label: 'SHA-256 Prefix' },
            { key: 'timestamp', label: 'Timestamp UTC' },
          ]}
        />
      </Panel>
    </div>
  );
}
