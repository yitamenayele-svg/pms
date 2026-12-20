import type {
  KpiCatalogueRecord,
  KpiHistoricalLog,
  KpiInspectionDetail,
} from '../data/epmsViewsData';
import type { EpmsNotification } from '../types/epms';

export interface TolerancePolicy {
  watchFloorPct: number;
  criticalFloorPct: number;
  maxQoqDropPct: number;
  autoEmailEnabled: boolean;
  ccExecutiveEmail: string;
  liveMonitorEnabled: boolean;
}

export const DEFAULT_TOLERANCE_POLICY: TolerancePolicy = {
  watchFloorPct: 80,
  criticalFloorPct: 70,
  maxQoqDropPct: -2.0,
  autoEmailEnabled: true,
  ccExecutiveEmail: 'yitamen.ayele@epss.gov.et',
  liveMonitorEnabled: true,
};

export type AlertRuleCode = 'CRITICAL_FLOOR' | 'WATCH_FLOOR' | 'QOQ_REGRESSION';
export type AlertSeverity = 'CRITICAL' | 'WARNING';

export interface KpiBreachEvaluation {
  kpiCode: string;
  kpiName: string;
  severity: AlertSeverity;
  ruleCode: AlertRuleCode;
  scorePct: number;
  toleranceThreshold: number;
  deviationPts: number;
  qoqDeltaPts: number;
  summary: string;
}

export interface EmailTriggerRecord {
  id: string;
  messageId: string;
  kpiCode: string;
  kpiName: string;
  perspective: string;
  severity: AlertSeverity;
  ruleCode: AlertRuleCode;
  scorePct: number;
  toleranceThreshold: number;
  deviationPts: number;
  qoqDeltaPts: number;
  toName: string;
  toEmail: string;
  ccEmails: string[];
  subject: string;
  bodyPreview: string;
  deliveryStatus: 'SENT_SMTP_TLS' | 'QUEUED' | 'SUPPRESSED';
  triggeredAt: string;
  triggerSource: 'AUTO_SCAN' | 'LIVE_TELEMETRY' | 'ACTUAL_SIMULATION';
}

export function computeQoqDelta(logs: KpiHistoricalLog[]): number {
  if (!logs || logs.length < 2) return 0;
  const latest = logs[logs.length - 1].scorePct;
  const prev = logs[logs.length - 2].scorePct;
  return Number((latest - prev).toFixed(1));
}

export function evaluateKpiTolerance(
  kpi: KpiCatalogueRecord,
  detail: KpiInspectionDetail,
  policy: TolerancePolicy
): KpiBreachEvaluation | null {
  const qoqDeltaPts = computeQoqDelta(detail.historicalLogs);

  if (kpi.scorePct < policy.criticalFloorPct) {
    const dev = Number((kpi.scorePct - policy.criticalFloorPct).toFixed(1));
    return {
      kpiCode: kpi.code,
      kpiName: kpi.name,
      severity: 'CRITICAL',
      ruleCode: 'CRITICAL_FLOOR',
      scorePct: kpi.scorePct,
      toleranceThreshold: policy.criticalFloorPct,
      deviationPts: dev,
      qoqDeltaPts,
      summary: `${kpi.code} dropped to ${kpi.scorePct.toFixed(1)}% (${dev.toFixed(1)} pts below ${policy.criticalFloorPct}% critical tolerance floor).`,
    };
  }

  if (kpi.scorePct < policy.watchFloorPct) {
    const dev = Number((kpi.scorePct - policy.watchFloorPct).toFixed(1));
    return {
      kpiCode: kpi.code,
      kpiName: kpi.name,
      severity: 'WARNING',
      ruleCode: 'WATCH_FLOOR',
      scorePct: kpi.scorePct,
      toleranceThreshold: policy.watchFloorPct,
      deviationPts: dev,
      qoqDeltaPts,
      summary: `${kpi.code} deviated to ${kpi.scorePct.toFixed(1)}% (${dev.toFixed(1)} pts below ${policy.watchFloorPct}% watch tolerance band).`,
    };
  }

  if (qoqDeltaPts <= policy.maxQoqDropPct) {
    return {
      kpiCode: kpi.code,
      kpiName: kpi.name,
      severity: 'WARNING',
      ruleCode: 'QOQ_REGRESSION',
      scorePct: kpi.scorePct,
      toleranceThreshold: policy.maxQoqDropPct,
      deviationPts: qoqDeltaPts,
      qoqDeltaPts,
      summary: `${kpi.code} suffered a QoQ drop of ${qoqDeltaPts.toFixed(1)} pts (exceeding max ${policy.maxQoqDropPct.toFixed(1)} pts regression tolerance).`,
    };
  }

  return null;
}

export function buildAutomatedEmailTrigger(
  kpi: KpiCatalogueRecord,
  detail: KpiInspectionDetail,
  breach: KpiBreachEvaluation,
  policy: TolerancePolicy,
  triggerSource: EmailTriggerRecord['triggerSource'],
  eventSuffix?: string
): { email: EmailTriggerRecord; notification: EpmsNotification } {
  const now = new Date();
  const stamp = now.toISOString().replace('T', ' ').slice(0, 19) + ' UTC';
  const msgHash = Math.random().toString(36).slice(2, 8).toUpperCase();
  const owner = detail.ownerAccountability;
  const ccList = [policy.ccExecutiveEmail].filter(
    (e) => e && e.toLowerCase() !== owner.ownerEmail.toLowerCase()
  );

  const ruleText =
    breach.ruleCode === 'CRITICAL_FLOOR'
      ? `Critical Floor (< ${breach.toleranceThreshold}%)`
      : breach.ruleCode === 'WATCH_FLOOR'
      ? `Watch Tolerance (< ${breach.toleranceThreshold}%)`
      : `QoQ Regression (<= ${breach.toleranceThreshold} pts)`;

  const subject = `[EPMS ${breach.severity} ALERT] ${kpi.code}: ${kpi.name} (${kpi.scorePct.toFixed(1)}%)`;
  const bodyPreview =
    `Automated Governance Escalation (${ruleText})\n` +
    `Metric: ${kpi.code} — ${kpi.name} (${kpi.perspective})\n` +
    `Current Score: ${kpi.scorePct.toFixed(1)}% | Actual: ${kpi.actual}${kpi.unitMeasure} vs Target: ${kpi.target}${kpi.unitMeasure}\n` +
    `QoQ Momentum: ${breach.qoqDeltaPts >= 0 ? '+' : ''}${breach.qoqDeltaPts.toFixed(1)} pts\n` +
    `Assigned Owner: ${owner.primaryOwner} (${owner.ownerRole})\n` +
    `Executive Sponsor: ${owner.executiveSponsor}\n` +
    `Required Action: Log root-cause variance note and remediation milestone within ${owner.slaCadence}.`;

  const suffix = eventSuffix ?? breach.ruleCode;

  const email: EmailTriggerRecord = {
    id: `eml-${kpi.code}-${suffix}`,
    messageId: `<epms-alert-${kpi.code.toLowerCase()}-${msgHash}@epss.gov.et>`,
    kpiCode: kpi.code,
    kpiName: kpi.name,
    perspective: kpi.perspective,
    severity: breach.severity,
    ruleCode: breach.ruleCode,
    scorePct: breach.scorePct,
    toleranceThreshold: breach.toleranceThreshold,
    deviationPts: breach.deviationPts,
    qoqDeltaPts: breach.qoqDeltaPts,
    toName: owner.primaryOwner,
    toEmail: owner.ownerEmail,
    ccEmails: ccList,
    subject,
    bodyPreview,
    deliveryStatus: policy.autoEmailEnabled ? 'SENT_SMTP_TLS' : 'SUPPRESSED',
    triggeredAt: stamp,
    triggerSource,
  };

  const notification: EpmsNotification = {
    id: `notif-kpi-${kpi.code}-${suffix}`,
    title: `${breach.severity === 'CRITICAL' ? 'Critical' : 'Tolerance'} Breach: ${kpi.code} (${kpi.scorePct.toFixed(1)}%)`,
    body: `${breach.summary} ${
      policy.autoEmailEnabled
        ? `Auto-email sent to ${owner.ownerEmail}${ccList.length ? ` (CC: ${ccList.join(', ')})` : ''}.`
        : 'Auto-email dispatch paused by policy.'
    }`,
    category: breach.severity === 'CRITICAL' ? 'RISK' : 'GOVERNANCE',
    timestamp: triggerSource === 'AUTO_SCAN' ? 'Just now (Live Scan)' : 'Just now',
    targetViewId: 'dashboard-executive',
    unread: true,
  };

  return { email, notification };
}
