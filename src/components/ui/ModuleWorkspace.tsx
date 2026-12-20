import React from 'react';

export function ModuleHeader({
  title,
  subtitle,
  actions,
}: {
  title: string;
  subtitle: string;
  actions?: React.ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4 mb-5">
      <div>
        <h1 className="text-xl sm:text-2xl font-bold text-slate-900 dark:text-slate-100 tracking-tight font-display">
          {title}
        </h1>
        <p className="text-xs sm:text-[13.5px] text-slate-500 dark:text-slate-400 mt-1 max-w-3xl">
          {subtitle}
        </p>
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2 shrink-0">{actions}</div>}
    </div>
  );
}

export function KpiMetricStrip({
  items,
}: {
  items: { label: string; value: string | number; note: string; tone?: 'teal' | 'emerald' | 'amber' | 'red' }[];
}) {
  const toneCard = {
    teal: 'bg-[#e3f9f6] border-[#c2f0ea] text-[#115e59] dark:bg-teal-950/35 dark:border-teal-900/60 dark:text-teal-100',
    emerald: 'bg-[#e7f8ee] border-[#cef0dc] text-[#0b5e2e] dark:bg-emerald-950/35 dark:border-emerald-900/60 dark:text-emerald-100',
    amber: 'bg-[#fef6dc] border-[#f9e7b1] text-[#92400e] dark:bg-amber-950/35 dark:border-amber-900/60 dark:text-amber-100',
    red: 'bg-[#fdeced] border-[#f9d2d5] text-[#991b1b] dark:bg-rose-950/35 dark:border-rose-900/60 dark:text-rose-100',
  };

  return (
    <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3.5 mb-5">
      {items.map((item) => (
        <div
          key={item.label}
          className={`border ${toneCard[item.tone ?? 'emerald']} rounded-xl p-4`}
        >
          <div className="text-xs font-medium opacity-85">{item.label}</div>
          <div className="mt-2 text-2xl font-bold tabular-nums font-display">
            {item.value}
          </div>
          <div className="mt-1 text-[11.5px] opacity-80">{item.note}</div>
        </div>
      ))}
    </div>
  );
}
