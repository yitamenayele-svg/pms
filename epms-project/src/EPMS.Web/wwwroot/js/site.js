// EPMS Enterprise Client Platform — DevExtreme 26.1.6 Component Factories, Theme Engine, Search & Shell Controls
window.epms = (function () {
    function esc(v) {
        if (v == null) return '';
        return String(v)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function apiError(xhr, fallback) {
        var r = xhr && xhr.responseJSON;
        if (r) {
            if (r.details && typeof r.details === 'string') return r.details;
            if (Array.isArray(r.details)) return r.details.join(' ');
            if (r.error) return r.error;
            if (r.title && r.errors) {
                var msgs = [];
                Object.keys(r.errors).forEach(function (k) { msgs = msgs.concat(r.errors[k]); });
                if (msgs.length) return msgs.join(' ');
            }
            if (r.title) return r.title;
        }
        return (xhr && xhr.statusText) || fallback || 'Request failed.';
    }

    function toast(message, type) {
        DevExpress.ui.notify({ message: message, width: 420 }, type || 'success', 3600);
    }

    function antiForgeryHeaders() {
        var token = document.querySelector('input[name="__RequestVerificationToken"]');
        return token ? { 'RequestVerificationToken': token.value } : {};
    }

    function postJson(url, data, method) {
        return $.ajax({
            url: url, type: method || 'POST', contentType: 'application/json',
            data: JSON.stringify(data || {}), headers: antiForgeryHeaders(), dataType: 'json'
        });
    }

    function getJson(url) { return $.getJSON(url); }
    function putJson(url, data) { return postJson(url, data, 'PUT'); }
    function deleteJson(url) {
        return $.ajax({ url: url, type: 'DELETE', headers: antiForgeryHeaders() });
    }

    function statusBadge(status) {
        var s = String(status || 'DRAFT').toUpperCase();
        var cls = 'grey';
        if (['ACTIVE', 'APPROVED', 'VERIFIED', 'COMPLETED', 'FINALIZED', 'ON_TRACK', 'HEALTHY', 'CLOSED', 'SUCCEEDED', 'PASS', 'CERTIFIED'].indexOf(s) >= 0) cls = 'green';
        else if (['DRAFT', 'OPEN', 'IN_PROGRESS', 'PENDING', 'SUBMITTED', 'MITIGATING', 'AT_RISK', 'UNDER_REVIEW', 'WARNING', 'EMERGING', 'CALCULATED'].indexOf(s) >= 0) cls = 'amber';
        else if (['REJECTED', 'BLOCKED', 'OFF_TRACK', 'OVERDUE', 'CRITICAL', 'FAILED', 'CANCELLED', 'ARCHIVED', 'HIGH', 'FAIL', 'RETURNED'].indexOf(s) >= 0) cls = 'red';
        else if (['STRATEGIC_PLAN', 'SUBORDINATE_PLAN', 'DEPARTMENT_PLAN', 'ANNUAL_PLAN', 'PRIMARY', 'READY_NOW'].indexOf(s) >= 0) cls = 'blue';
        return '<span class="badge ' + cls + '">' + esc(s) + '</span>';
    }

    function ragBadge(pct) {
        if (pct == null || isNaN(Number(pct))) return '<span class="badge grey">N/A</span>';
        var n = Number(pct);
        var cls = n >= 80 ? 'green' : n >= 60 ? 'amber' : 'red';
        return '<span class="badge ' + cls + ' epms-tabular">' + n.toFixed(1) + '%</span>';
    }

    function riskBadge(score) {
        var s = Number(score || 0);
        var band = s >= 15 ? 'CRITICAL' : s >= 10 ? 'HIGH' : s >= 5 ? 'MODERATE' : 'LOW';
        var cls = s >= 15 ? 'red' : s >= 10 ? 'amber' : s >= 5 ? 'blue' : 'green';
        return '<span class="badge ' + cls + ' epms-tabular">' + band + ' (' + s + ')</span>';
    }

    /* ---------- Theme Switcher (Light <-> Dark with instant DevExtreme swap) ---------- */
    var theme = (function () {
        var STORAGE_KEY = 'epms.theme';
        function current() {
            var attr = document.documentElement.getAttribute('data-theme');
            if (attr === 'dark' || attr === 'light') return attr;
            return (window.epmsSettings && window.epmsSettings.defaultTheme === 'dark') ? 'dark' : 'light';
        }
        function apply(mode, persist) {
            var next = (mode === 'dark') ? 'dark' : 'light';
            document.documentElement.setAttribute('data-theme', next);
            var dxLink = document.getElementById('epmsDxThemeCss');
            if (dxLink) {
                var targetHref = next === 'dark' ? dxLink.getAttribute('data-dark-href') : dxLink.getAttribute('data-light-href');
                if (targetHref && dxLink.getAttribute('href') !== targetHref) {
                    dxLink.setAttribute('href', targetHref);
                }
            }
            var icon = document.getElementById('epmsThemeIcon');
            if (icon) icon.className = next === 'dark' ? 'dx-icon sun' : 'dx-icon moon';
            var btn = document.getElementById('epmsThemeToggle');
            if (btn) btn.setAttribute('aria-pressed', next === 'dark' ? 'true' : 'false');
            if (persist) localStorage.setItem(STORAGE_KEY, next);
            window.dispatchEvent(new CustomEvent('epms:themeChanged', { detail: { theme: next } }));
            return next;
        }
        function toggle() { return apply(current() === 'dark' ? 'light' : 'dark', true); }
        function init() {
            var saved = localStorage.getItem(STORAGE_KEY);
            apply(saved || current(), false);
        }
        return { current: current, apply: apply, toggle: toggle, init: init };
    })();

    function openCrud(opts) {
        var formData = Object.assign({}, opts.data || {});
        var popup = $('<div class="epms-crud-popup">').appendTo(document.body);
        var isWide = (opts.fields || []).length > 4 || !!opts.wide;
        function buildRules(f) {
            var r = [];
            if (f.required) r.push({ type: 'required', message: (f.label || f.name) + ' is required.' });
            if (f.min != null || f.max != null) r.push({ type: 'range', min: f.min, max: f.max, message: 'Value is outside the allowed range.' });
            if (f.maxLength) r.push({ type: 'stringLength', max: f.maxLength, message: 'Maximum ' + f.maxLength + ' characters.' });
            if (f.pattern) r.push({ type: 'pattern', pattern: f.pattern, message: f.patternMessage || 'Invalid format.' });
            if (f.email) r.push({ type: 'email', message: 'Enter a valid email address.' });
            return r;
        }
        popup.dxPopup({
            title: opts.title, width: Math.min(isWide ? 800 : 620, window.innerWidth - 24), height: 'auto', maxHeight: '90vh',
            showTitle: true, dragEnabled: true, resizeEnabled: true, closeOnOutsideClick: false,
            onHidden: function () { popup.remove(); },
            contentTemplate: function (contentElement) {
                if (opts.intro) {
                    $('<div class="epms-callout" style="margin-bottom:12px">').text(opts.intro).appendTo(contentElement);
                }
                var formEl = $('<div>').appendTo(contentElement);
                var items = (opts.fields || []).map(function (f) {
                    var editorType = f.type === 'number' ? 'dxNumberBox' : f.type === 'date' ? 'dxDateBox'
                        : f.type === 'select' ? 'dxSelectBox' : f.type === 'textarea' ? 'dxTextArea'
                        : f.type === 'checkbox' ? 'dxCheckBox' : f.type === 'tags' ? 'dxTagBox' : 'dxTextBox';
                    var eo = {};
                    if (f.type === 'select' || f.type === 'tags') eo = { items: f.items || [], displayExpr: f.displayExpr || 'text', valueExpr: f.valueExpr || 'id', searchEnabled: true, showClearButton: !f.required, showSelectionControls: f.type === 'tags' };
                    if (f.type === 'number') eo = { min: f.min, max: f.max, format: f.format || '#,##0.##', showSpinButtons: true };
                    if (f.type === 'date') eo = { displayFormat: f.withTime ? 'yyyy-MM-dd HH:mm' : 'yyyy-MM-dd', type: f.withTime ? 'datetime' : 'date', useMaskBehavior: true };
                    if (f.type === 'textarea') eo = { height: f.height || 86, autoResizeEnabled: true };
                    if (f.maxLength && f.type !== 'number') eo.maxLength = f.maxLength;
                    if (f.placeholder) eo.placeholder = f.placeholder;
                    if (f.readOnly) eo.readOnly = true;
                    if (f.editorOptions) Object.assign(eo, f.editorOptions);
                    return {
                        dataField: f.name, label: { text: f.label || f.name },
                        helpText: f.hintText || f.helpText,
                        editorType: editorType, editorOptions: eo,
                        isRequired: !!f.required, validationRules: buildRules(f),
                        colSpan: f.colSpan || (f.type === 'textarea' ? 2 : 1),
                        visible: f.visibleWhen ? !!f.visibleWhen(formData) : (f.visible !== false)
                    };
                });
                var warnBanner = $('<div class="epms-callout" style="display:none;margin-top:10px;border-left:4px solid #d97706;background:#fffbeb;color:#92400e;font-size:12.5px"></div>');
                var isBlockedByWarning = false;
                function setWarning(msg, block) {
                    isBlockedByWarning = !!block;
                    if (msg) { warnBanner.text(msg).show(); } else { warnBanner.hide().text(''); }
                }
                var form = formEl.dxForm({
                    formData: formData, items: items, showValidationSummary: true, showColonAfterLabel: false,
                    colCountByScreen: { xs: 1, sm: 1, md: isWide ? 2 : 1, lg: isWide ? 2 : 1 },
                    onFieldDataChanged: function (ev) {
                        (opts.fields || []).forEach(function (f) {
                            if (f.visibleWhen) form.itemOption(f.name, 'visible', !!f.visibleWhen(formData));
                        });
                        if (opts.onFieldChanged) opts.onFieldChanged(ev, form, formData, setWarning);
                    }
                }).dxForm('instance');
                warnBanner.appendTo(contentElement);
                if (opts.onFormReady) opts.onFormReady(form, formData, setWarning);
                var btnRow = $('<div class="epms-form-actions">').appendTo(contentElement);
                $('<div>').appendTo(btnRow).dxButton({
                    text: opts.saveText || 'Save', icon: 'save', type: 'success', onClick: function () {
                        if (!form.validate().isValid) { toast('Please complete all required fields.', 'warning'); return; }
                        if (isBlockedByWarning) { toast(warnBanner.text() || 'Resolve the duplicate warning before saving.', 'warning'); return; }
                        if (opts.validate) {
                            var customErr = opts.validate(Object.assign({}, formData));
                            if (customErr) { toast(customErr, 'warning'); return; }
                        }
                        var payload = opts.transform ? opts.transform(Object.assign({}, formData)) : formData;
                        postJson(opts.url, payload, opts.method || 'POST')
                            .done(function (resp) { toast(opts.successMessage || 'Saved successfully.'); popup.dxPopup('hide'); if (opts.onSaved) opts.onSaved(resp); })
                            .fail(function (xhr) { toast('Save failed: ' + apiError(xhr), 'error'); });
                    }
                });
                $('<div>').appendTo(btnRow).dxButton({ text: 'Cancel', icon: 'close', onClick: function () { popup.dxPopup('hide'); } });
            }
        }).dxPopup('instance').show();
    }

    function grid(selector, opts) {
        opts = opts || {};
        var isClientData = Array.isArray(opts.data);
        var store = isClientData ? opts.data : {
            load: function (loadOptions) {
                var params = { skip: loadOptions.skip || 0, take: loadOptions.take || 20, requireTotalCount: true };
                if (loadOptions.sort) params.sort = JSON.stringify(loadOptions.sort);
                if (loadOptions.filter) params.filter = JSON.stringify(loadOptions.filter);
                if (loadOptions.group) params.group = JSON.stringify(loadOptions.group);
                if (loadOptions.totalSummary) params.totalSummary = JSON.stringify(loadOptions.totalSummary);
                if (loadOptions.groupSummary) params.groupSummary = JSON.stringify(loadOptions.groupSummary);
                return $.ajax({ url: opts.url, data: params, dataType: 'json' });
            }
        };
        if (!isClientData && opts.createUrl) store.insert = function (values) { return postJson(opts.createUrl, values, 'POST'); };
        if (!isClientData && opts.updateUrl) store.update = function (key, values) { return postJson(opts.updateUrl(key), values, 'PUT'); };
        if (!isClientData && opts.deleteUrl) store.remove = function (key) { return deleteJson(opts.deleteUrl(key)); };

        var allowGrouping = !!opts.allowGrouping;
        var hasSummary = !!opts.summary;

        var cfg = {
            dataSource: isClientData ? store : { store: store },
            keyExpr: opts.keyField || 'id',
            remoteOperations: isClientData ? false : {
                paging: true, sorting: true, filtering: true,
                grouping: allowGrouping, summary: allowGrouping || hasSummary
            },
            paging: { pageSize: opts.pageSize || (window.epmsSettings && window.epmsSettings.pageSize) || 20 },
            pager: { visible: true, showPageSizeSelector: true, allowedPageSizes: [10, 20, 50, 100, 200], showInfo: true, showNavigationButtons: true },
            searchPanel: { visible: opts.searchPanel !== false, width: 250, placeholder: 'Search grid…' },
            filterRow: { visible: !!opts.filterRow },
            filterPanel: { visible: !!opts.filterPanel, filterEnabled: true },
            headerFilter: { visible: opts.headerFilter !== false },
            groupPanel: { visible: allowGrouping },
            grouping: { autoExpandAll: false },
            columnChooser: { enabled: true, mode: 'select' },
            columnFixing: { enabled: true },
            hoverStateEnabled: true,
            stateStoring: opts.stateStoring === false ? { enabled: false } : { enabled: true, type: 'localStorage', storageKey: 'epms-grid:v2:' + location.pathname + ':' + (opts.url || '') + ':' + selector },
            showBorders: true, showRowLines: true, rowAlternationEnabled: true, columnAutoWidth: true, wordWrapEnabled: !!opts.wordWrapEnabled,
            selection: { mode: opts.selectionMode || 'single', showCheckBoxesMode: (opts.selectionMode === 'multiple') ? 'always' : 'onClick', allowSelectAll: opts.selectionMode === 'multiple' },
            editing: opts.editing || { mode: opts.editMode || 'row', allowUpdating: !!opts.updateUrl, allowAdding: !!opts.createUrl, allowDeleting: !!opts.deleteUrl, popup: { width: 720, height: 'auto', maxHeight: '88vh' }, form: { colCountByScreen: { xs: 1, md: 2, lg: 2 } }, texts: { confirmDeleteMessage: 'Delete this record?' } },
            onRowClick: opts.onRowClick,
            onRowDblClick: opts.onRowDblClick,
            onSelectionChanged: opts.onSelectionChanged,
            onRowPrepared: opts.onRowPrepared,
            onCellPrepared: opts.onCellPrepared,
            onContentReady: opts.onContentReady,
            onToolbarPreparing: function (e) {
                e.toolbarOptions.items.unshift(
                    { location: 'before', widget: 'dxButton', options: { icon: 'refresh', hint: 'Refresh data', onClick: function () { e.component.refresh(); } } },
                    { location: 'before', widget: 'dxButton', options: { icon: 'exportselected', text: 'Export CSV', hint: 'Export current/filtered rows to CSV', onClick: function () { exportCsv(e.component, opts.exportFileName, opts.url, isClientData); } } }
                );
                if (opts.selectionMode === 'multiple') {
                    e.toolbarOptions.items.unshift(
                        { location: 'before', widget: 'dxButton', options: { icon: 'export', text: 'Export Selected', hint: 'Export selected rows to CSV', onClick: function () { exportSelected(e.component, opts.exportFileName); } } }
                    );
                    if (opts.bulkDeleteUrl) {
                        e.toolbarOptions.items.unshift(
                            { location: 'before', widget: 'dxButton', options: { icon: 'trash', text: 'Delete Selected', type: 'danger', hint: 'Delete all selected rows', onClick: function () { deleteSelected(e, opts); } } }
                        );
                    }
                }
                (opts.extraToolbar || []).forEach(function (b) { e.toolbarOptions.items.unshift(b); });
            }
        };
        if (opts.columns) cfg.columns = opts.columns;
        if (opts.summary) cfg.summary = opts.summary;
        if (opts.masterDetail) cfg.masterDetail = opts.masterDetail;
        if (opts.height) cfg.height = opts.height;
        $(selector).dxDataGrid(cfg);
        return $(selector).dxDataGrid('instance');
    }

    function exportCsv(gridInstance, baseName, remoteUrl, isClientData) {
        var name = (baseName || 'epms-export') + '.csv';
        if (!isClientData && remoteUrl) {
            var combined = gridInstance.getCombinedFilter(true);
            var params = { skip: 0, take: 2000 };
            if (combined) params.filter = JSON.stringify(combined);
            $.getJSON(remoteUrl, params).done(function (resp) {
                var rows = (resp && resp.data) ? resp.data : (Array.isArray(resp) ? resp : []);
                if (!rows.length) { toast('No rows matched the current filter.', 'warning'); return; }
                exportRowsCsv(rows, name);
            }).fail(function () {
                var vis = gridInstance.getVisibleRows().map(function (r) { return r.data; }).filter(Boolean);
                exportRowsCsv(vis, name);
            });
            return;
        }
        var rows = gridInstance.getVisibleRows().map(function (r) { return r.data; }).filter(Boolean);
        if (!rows.length) { toast('No visible rows to export.', 'warning'); return; }
        exportRowsCsv(rows, name);
    }

    function exportSelected(gridInstance, baseName) {
        var rows = gridInstance.getSelectedRowsData();
        if (!rows || !rows.length) { toast('Select at least one row first.', 'warning'); return; }
        exportRowsCsv(rows, (baseName || 'epms-export') + '-selected.csv');
    }

    function exportRowsCsv(rows, filename) {
        if (!rows || !rows.length) { toast('Nothing to export.', 'warning'); return; }
        var cols = Object.keys(rows[0]).filter(function (k) { return k !== 'rowVersion'; });
        var csv = cols.join(',') + '\n' + rows.map(function (r) {
            return cols.map(function (c) { var v = r[c]; return v == null ? '' : '"' + String(v).replace(/"/g, '""') + '"'; }).join(',');
        }).join('\n');
        var a = document.createElement('a');
        a.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
        a.download = filename || 'epms-export.csv'; a.click();
        URL.revokeObjectURL(a.href);
        toast('Exported ' + rows.length + ' row(s) to CSV.');
    }

    function deleteSelected(e, opts) {
        var keys = e.component.getSelectedRowKeys();
        if (!keys.length) { toast('Select at least one row first.', 'warning'); return; }
        confirmAction('Delete selected', 'Delete ' + keys.length + ' selected record(s)? This cannot be undone.', function () {
            var chain = $.Deferred().resolve();
            keys.forEach(function (k) {
                chain = chain.then(function () { return deleteJson(opts.bulkDeleteUrl(k)); });
            });
            chain.done(function () { toast('Deleted ' + keys.length + ' record(s).'); e.component.refresh(); })
                .fail(function (xhr) { toast('Bulk delete stopped: ' + apiError(xhr), 'error'); e.component.refresh(); });
        });
    }

    function confirmAction(title, message, onYes) {
        var p = $('<div>').appendTo(document.body).dxPopup({
            title: title, width: 440, height: 'auto', showTitle: true, closeOnOutsideClick: false,
            onHidden: function () { p.remove(); },
            contentTemplate: function (el) {
                $('<p style="margin:4px 0 0;line-height:1.5">').text(message).appendTo(el);
                var row = $('<div class="epms-form-actions">').appendTo(el);
                $('<div>').appendTo(row).dxButton({ text: 'Confirm', icon: 'check', type: 'success', onClick: function () { p.dxPopup('hide'); onYes(); } });
                $('<div>').appendTo(row).dxButton({ text: 'Cancel', icon: 'close', onClick: function () { p.dxPopup('hide'); } });
            }
        }).dxPopup('instance');
        p.show();
    }

    function lookupItems(kind, parentId, perspectiveId) {
        var q = [];
        if (parentId) q.push('parentId=' + encodeURIComponent(parentId));
        if (perspectiveId) q.push('perspectiveId=' + encodeURIComponent(perspectiveId));
        return $.getJSON('/api/v1/lookups/' + kind + (q.length ? '?' + q.join('&') : ''));
    }

    function fillSelect(el, kind, parentId, placeholder, perspectiveId) {
        return lookupItems(kind, parentId, perspectiveId).done(function (items) {
            var sel = $(el); sel.empty();
            if (placeholder !== false) sel.append($('<option value="">').text(typeof placeholder === 'string' ? placeholder : '— select —'));
            (items || []).forEach(function (i) { sel.append($('<option>').val(i.id).text((i.code ? i.code + ' · ' : '') + i.label)); });
        });
    }

    function lookupSelectBox(selector, kind, opts) {
        opts = opts || {};
        var store = { load: function () { return lookupItems(kind, opts.parentId, opts.perspectiveId); } };
        $(selector).dxSelectBox({
            dataSource: { store: store }, displayExpr: 'label', valueExpr: 'id', searchEnabled: true,
            showClearButton: !!opts.showClearButton,
            placeholder: opts.placeholder || 'Select…', width: opts.width || 280, value: opts.value || null,
            elementAttr: { 'aria-label': opts.placeholder || kind },
            onValueChanged: opts.onValueChanged
        });
        return $(selector).dxSelectBox('instance');
    }

    function pickLookup(kind, title, parentId) {
        var d = $.Deferred();
        var box = $('<div>').appendTo(document.body);
        var selVal = null, settled = false;
        box.dxPopup({
            title: title, width: 440, height: 'auto', showTitle: true, closeOnOutsideClick: true,
            onHidden: function () { if (!settled) { settled = true; d.reject(null); } box.remove(); },
            contentTemplate: function (el) {
                var holder = $('<div>').appendTo(el);
                lookupSelectBox(holder, kind, {
                    width: '100%', placeholder: title, parentId: parentId,
                    onValueChanged: function (e) { selVal = e.value; }
                });
                var row = $('<div class="epms-form-actions">').appendTo(el);
                $('<div>').appendTo(row).dxButton({
                    text: 'OK', icon: 'check', type: 'success', onClick: function () {
                        if (!selVal) { toast('Select a value first.', 'warning'); return; }
                        settled = true; d.resolve(selVal); box.dxPopup('hide');
                    }
                });
                $('<div>').appendTo(row).dxButton({ text: 'Cancel', icon: 'close', onClick: function () { box.dxPopup('hide'); } });
            }
        }).dxPopup('show');
        return d.promise();
    }

    function tree(selector, opts) {
        opts = opts || {};
        var dataSource = opts.data ? opts.data : { store: { load: function () { return $.getJSON(opts.url); } } };
        $(selector).dxTreeList({
            dataSource: dataSource,
            keyExpr: opts.keyExpr || 'id', parentIdExpr: opts.parentIdExpr || 'parentId',
            autoExpandAll: opts.autoExpandAll !== false, expandedExpr: opts.expandedExpr || undefined,
            columns: opts.columns, showRowLines: true, showBorders: true, columnAutoWidth: true, wordWrapEnabled: !!opts.wordWrapEnabled,
            searchPanel: { visible: opts.searchPanel !== false },
            headerFilter: { visible: true }, filterRow: { visible: !!opts.filterRow },
            columnChooser: { enabled: true },
            editing: opts.editing || undefined,
            selection: { mode: opts.selectionMode || 'single', recursive: !!opts.recursiveSelection },
            onRowDblClick: opts.onRowDblClick, onSelectionChanged: opts.onSelectionChanged,
            onRowUpdating: opts.onRowUpdating, onRowPrepared: opts.onRowPrepared,
            onToolbarPreparing: function (e) {
                e.toolbarOptions.items.unshift(
                    { location: 'before', widget: 'dxButton', options: { icon: 'refresh', hint: 'Refresh', onClick: function () { e.component.refresh(); } } },
                    { location: 'before', widget: 'dxButton', options: { icon: 'exportselected', text: 'Export', hint: 'Export visible rows to CSV', onClick: function () {
                        var rows = e.component.getVisibleRows().map(function (r) { return r.data; });
                        exportRowsCsv(rows, (opts.exportFileName || 'epms-tree-export') + '.csv');
                    } } }
                );
                (opts.extraToolbar || []).forEach(function (b) { e.toolbarOptions.items.unshift(b); });
            }
        });
        return $(selector).dxTreeList('instance');
    }

    function chart(selector, opts) {
        opts = opts || {};
        $(selector).dxChart(Object.assign({
            animation: { enabled: true, duration: 600, easing: 'easeOutCubic' },
            tooltip: { enabled: true },
            legend: { verticalAlignment: 'bottom', horizontalAlignment: 'center' },
            export: { enabled: true }, adaptiveLayout: { width: 320 },
            valueAxis: { valueMarginsEnabled: false }
        }, opts));
        return $(selector).dxChart('instance');
    }

    function epmsGaugeRanges(max) {
        return [
            { startValue: 0, endValue: Math.round(max * 0.5), color: '#d73027' },
            { startValue: Math.round(max * 0.5), endValue: Math.round(max * 0.8), color: '#e8a33d' },
            { startValue: Math.round(max * 0.8), endValue: max, color: '#1a9850' }
        ];
    }

    function gauge(selector, value, opts) {
        opts = opts || {};
        var max = opts.max || 120, v = value == null ? 0 : Math.max(0, Math.min(max, Number(value)));
        $(selector).dxCircularGauge({
            value: v, startValue: 0, endValue: max,
            title: opts.title ? { text: opts.title, font: { size: 14, weight: 600 } } : undefined,
            subtitle: { text: opts.subtitle || (value == null ? 'No data' : v.toFixed(opts.decimals != null ? opts.decimals : 1) + (opts.unit || '%')), font: { size: 13 } },
            geometry: { startAngle: 225, endAngle: 315 },
            scale: { startValue: 0, endValue: max, majorTick: { tickInterval: opts.tickInterval || 20 }, minorTick: { visible: false }, label: { font: { size: 10 } } },
            rangeContainer: { backgroundColor: 'transparent', ranges: epmsGaugeRanges(max), verticalIndent: 12 },
            valueIndicator: { type: 'spindle', color: '#16a34a', size: 6, offset: 6 },
            size: { height: opts.height || 220, width: opts.width || 260 },
            animation: { enabled: true, duration: 750 },
            elementAttr: { 'aria-label': (opts.title || 'Gauge') + ': ' + v }
        });
        return $(selector).dxCircularGauge('instance');
    }

    function linearGauge(selector, value, opts) {
        opts = opts || {};
        var max = opts.max || 120, v = value == null ? 0 : Math.max(0, Math.min(max, Number(value)));
        var el = $(selector);
        if (opts.label) el.append($('<div class="epms-gauge-label">').text(opts.label + ' — ' + (value == null ? '—' : v.toFixed(1) + (opts.unit || '%'))));
        el.append($('<div>').dxLinearGauge({
            value: v, geometry: { orientation: 'horizontal' },
            scale: { startValue: 0, endValue: max, verticalEdge: 'bottom', horizontalEdge: 'inside', majorTick: { tickInterval: opts.tickInterval || 20 }, minorTick: { visible: false }, label: { font: { size: 10 }, visible: opts.showLabels !== false } },
            rangeContainer: { ranges: epmsGaugeRanges(max), verticalIndent: 8, backgroundColor: 'transparent' },
            valueIndicator: { type: 'rectangle', color: '#16a34a', size: 10, offset: 4 },
            size: { height: 64, width: '100%' }, animation: { enabled: true, duration: 700 }
        }));
        return el;
    }

    function barGauge(selector, opts) {
        opts = opts || {};
        $(selector).dxBarGauge({
            values: opts.values || [], startValue: 0, endValue: opts.max || 100,
            palette: opts.palette || ['#16a34a', '#0d9488', '#2563eb', '#d97706', '#dc2626', '#7c3aed', '#64748b'],
            label: { visible: opts.labels !== false, font: { size: 12 } },
            title: opts.title ? { text: opts.title, font: { size: 14, weight: 600 } } : undefined,
            tooltip: { enabled: true, customizeTooltip: function (a) { return { text: (a.valueText || '') + (opts.unit || '%') }; } },
            size: opts.size || { height: 240 }, animation: { enabled: true, duration: 700 },
            elementAttr: { 'aria-label': opts.title || 'Bar gauge' }
        });
        return $(selector).dxBarGauge('instance');
    }

    function progress(selector, value, opts) {
        opts = opts || {};
        var max = opts.max || 100, v = value == null ? 0 : Math.max(0, Math.min(max, Number(value)));
        $(selector).dxProgressBar({
            min: 0, max: max, value: v, showStatus: opts.showStatus !== false, width: '100%',
            statusFormat: function (val, valPercent) { return Math.round(valPercent) + '%'; },
            elementAttr: { 'aria-label': (opts.label || 'Progress') + ': ' + Math.round(v / max * 100) + '%' }
        });
        return $(selector).dxProgressBar('instance');
    }

    function pivot(selector, data, fields, opts) {
        opts = opts || {};
        $(selector).dxPivotGrid({
            dataSource: { remote: false, store: data || [], fields: fields || [] },
            allowSortingBySummary: { enabled: true }, allowFiltering: true, allowExpanding: true,
            filtering: { enabled: true }, showBorders: true,
            showRowTotals: true, showRowGrandTotals: true, showColumnTotals: true, showColumnGrandTotals: true,
            fieldChooser: { enabled: true, allowSearch: true },
            fieldPanel: { visible: true },
            headerFilter: { allowSearch: true, showRelevantValues: false },
            scrolling: { mode: 'virtual' },
            height: opts.height || 540,
            onCellPrepared: opts.onCellPrepared,
            elementAttr: { 'aria-label': opts.title || 'Pivot grid' }
        });
        return $(selector).dxPivotGrid('instance');
    }

    function gantt(selector, opts) {
        $(selector).dxGantt(Object.assign({
            scaleType: 'weeks',
            taskListWidth: 420,
            editing: { enabled: true, allowTaskUpdating: true, allowTaskDeleting: false, allowTaskAdding: false, allowDependencyAdding: false },
            toolbar: { items: ['undo', 'redo', 'separator', 'collapseAll', 'expandAll', 'separator', 'zoomIn', 'zoomOut', 'separator', 'fullScreen'] }
        }, opts || {}));
        return $(selector).dxGantt('instance');
    }

    function scheduler(selector, opts) {
        $(selector).dxScheduler(Object.assign({
            views: ['month', 'week', 'agenda'],
            currentView: 'month',
            height: 620,
            editing: false
        }, opts || {}));
        return $(selector).dxScheduler('instance');
    }

    function toolbar(selector, items) {
        $(selector).dxToolbar({
            items: (items || []).map(function (i) {
                return { location: i.location || 'before', widget: 'dxButton', options: { text: i.text, icon: i.icon, type: i.type, hint: i.hint, disabled: !!i.disabled, onClick: i.onClick } };
            })
        });
        return $(selector).dxToolbar('instance');
    }

    function tabs(selector, tabList, opts) {
        opts = opts || {};
        $(selector).dxTabPanel({
            dataSource: tabList.map(function (t) { return { title: t.title, icon: t.icon }; }),
            deferRendering: false, showNavButtons: true, animationEnabled: true, loop: false,
            selectedIndex: opts.selectedIndex || 0,
            itemTemplate: function (itemData, index, element) { tabList[index].render($(element)); },
            onSelectionChanged: opts.onSelectionChanged
        });
        return $(selector).dxTabPanel('instance');
    }

    /* Fix: supports BOTH builder function(el) AND array of { label, value } rows */
    function openDetail(title, buildOrRows, width) {
        var popup = $('<div>').appendTo(document.body);
        popup.dxPopup({
            title: title, width: Math.min(width || 600, window.innerWidth - 24), height: 'auto', maxHeight: '88vh',
            showTitle: true, dragEnabled: true, resizeEnabled: true, closeOnOutsideClick: true,
            onHidden: function () { popup.remove(); },
            contentTemplate: function (el) {
                if (typeof buildOrRows === 'function') {
                    buildOrRows(el);
                } else if (Array.isArray(buildOrRows)) {
                    var list = $('<div class="epms-detail-list">').appendTo(el);
                    buildOrRows.forEach(function (item) {
                        var row = $('<div class="epms-detail-row">').appendTo(list);
                        $('<div class="epms-detail-lbl">').text(item.label || '').appendTo(row);
                        var valEl = $('<div class="epms-detail-val">').appendTo(row);
                        if (item.html != null) valEl.html(item.html);
                        else valEl.text(item.value == null ? '—' : String(item.value));
                    });
                }
                var row = $('<div class="epms-form-actions">').appendTo(el);
                $('<div>').appendTo(row).dxButton({ text: 'Close', icon: 'close', onClick: function () { popup.dxPopup('hide'); } });
            }
        }).dxPopup('instance').show();
        return popup;
    }

    function openWorkflowHistory(instanceId, title) {
        if (!instanceId) { toast('No workflow instance ID available.', 'warning'); return; }
        $.getJSON('/api/v1/workflows/' + encodeURIComponent(instanceId) + '/history').done(function (rows) {
            openDetail(title || 'Workflow Transition History', function (el) {
                var list = rows || [];
                if (!list.length) {
                    $('<div class="epms-empty">').text('No transitions recorded yet.').appendTo(el);
                    return;
                }
                $('<div>').appendTo(el).dxDataGrid({
                    dataSource: list,
                    keyExpr: 'actionLogId',
                    showBorders: true, rowAlternationEnabled: true, paging: { pageSize: 10 },
                    columns: [
                        { dataField: 'action', caption: 'Action', width: 120, cellTemplate: function (c, i) { c.html(statusBadge(i.value)); } },
                        { dataField: 'fromStep', caption: 'From Step', width: 120 },
                        { dataField: 'toStep', caption: 'To Step', width: 120 },
                        { dataField: 'actorUserId', caption: 'Actor', width: 180 },
                        { dataField: 'comment', caption: 'Comment / Rationale' },
                        { dataField: 'createdAtUtc', caption: 'Timestamp', dataType: 'datetime', width: 165, sortOrder: 'desc' }
                    ]
                });
            }, 820);
        }).fail(function (xhr) { toast(apiError(xhr), 'error'); });
    }

    var savedViews = {
        load: function (pageKey) { return $.getJSON('/api/v1/saved-views?pageKey=' + encodeURIComponent(pageKey)); },
        save: function (v) { return postJson('/api/v1/saved-views', v); },
        applyDefault: function (pageKey, apply) {
            return this.load(pageKey).done(function (views) {
                var def = (views || []).find(function (v) { return v.isDefault; });
                if (def) { try { apply(JSON.parse(def.stateJson || '{}'), def); } catch (e) { } }
            });
        }
    };

    function bindGlobalSearch(inputSel) {
        var debounce = null;
        var activeIdx = -1;
        function highlightHit(box) {
            var hits = box.find('.epms-search-hit');
            hits.removeClass('is-active');
            if (activeIdx >= 0 && activeIdx < hits.length) {
                hits.eq(activeIdx).addClass('is-active');
            }
        }
        $(inputSel).on('input', function () {
            var q = $(this).val().trim();
            clearTimeout(debounce);
            activeIdx = -1;
            if (q.length < 2) { $('#epmsSearchResults').hide(); return; }
            debounce = setTimeout(function () {
                $.getJSON('/api/v1/search?q=' + encodeURIComponent(q) + '&take=8').done(function (r) {
                    var box = $('#epmsSearchResults'); box.empty();
                    function hit(kind, label, href) {
                        var a = $('<a class="epms-search-hit">').attr('href', href);
                        var left = $('<span>').append($('<b>').text(kind + ': ')).append($('<span>').text(label));
                        a.append(left).append($('<span class="badge grey">').text(kind));
                        box.append(a);
                    }
                    (r.employees || []).forEach(function (e) { hit('Employee', e.fullNameEn, '/Org/EmployeeDetail?id=' + e.employeeId); });
                    (r.units || []).forEach(function (u) { hit('Unit', u.nameEn, '/Org/UnitDetail?id=' + u.unitId); });
                    (r.objectives || []).forEach(function (o) { hit('Objective', o.titleEn, '/Planning/ObjectiveDetail?objectiveId=' + o.objectiveId); });
                    (r.kpis || []).forEach(function (k) { hit('KPI', k.nameEn, '/Planning/KpiDetail?kpiId=' + k.kpiId); });
                    if (!box.children().length) box.append($('<div class="epms-search-none">').text('No matches found for "' + q + '"'));
                    box.show();
                });
            }, 220);
        }).on('keydown', function (ev) {
            var box = $('#epmsSearchResults');
            var hits = box.find('.epms-search-hit');
            if (ev.key === 'Escape') { box.hide(); $(this).blur(); return; }
            if (!hits.length) return;
            if (ev.key === 'ArrowDown') { ev.preventDefault(); activeIdx = (activeIdx + 1) % hits.length; highlightHit(box); }
            else if (ev.key === 'ArrowUp') { ev.preventDefault(); activeIdx = (activeIdx - 1 + hits.length) % hits.length; highlightHit(box); }
            else if (ev.key === 'Enter' && activeIdx >= 0) { ev.preventDefault(); location.href = hits.eq(activeIdx).attr('href'); }
        });

        $(document).on('keydown', function (ev) {
            if ((ev.ctrlKey || ev.metaKey) && String(ev.key).toLowerCase() === 'k') {
                ev.preventDefault();
                var el = $(inputSel);
                if (el.length) { el.focus().select(); }
            }
        });
        $(document).on('click', function (ev) {
            if (!$(ev.target).closest('#epmsSearchWrap').length) $('#epmsSearchResults').hide();
        });
    }

    function refreshNotifications(openPopover) {
        var box = document.getElementById('epmsNotifList');
        return $.getJSON('/api/v1/notifications?unreadOnly=true&pageSize=10').done(function (resp) {
            var badge = document.getElementById('epmsBellBadge');
            var items = (resp && Array.isArray(resp.items)) ? resp.items : (Array.isArray(resp) ? resp : []);
            var unread = (resp && typeof resp.unreadCount === 'number') ? resp.unreadCount : items.length;
            if (badge) {
                badge.textContent = unread > 9 ? '9+' : String(unread);
                badge.hidden = unread === 0;
            }
            if (box) {
                var $box = $(box).empty();
                if (!items.length) {
                    $box.append($('<div class="epms-search-none">').text('All caught up — no unread alerts.'));
                } else {
                    items.forEach(function (n) {
                        var row = $('<a class="epms-notif-item">').attr('href', n.linkUrl || '/Workflow/Notifications');
                        row.append($('<span class="nt-title">').text(n.title || n.category || 'Notification'));
                        if (n.body) row.append($('<span>').text(n.body));
                        row.append($('<div class="nt-meta">').text((n.category || 'SYSTEM') + (n.createdAtUtc ? ' · ' + new Date(n.createdAtUtc).toLocaleString() : '')));
                        row.on('click', function () {
                            postJson('/api/v1/notifications/' + n.notificationId + '/read', {});
                        });
                        $box.append(row);
                    });
                }
            }
            if (openPopover) {
                var pop = document.getElementById('epmsNotifPopover');
                if (pop) pop.hidden = false;
            }
        }).fail(function () { });
    }

    function initShell() {
        theme.init();
        var shell = document.getElementById('epmsShell');
        if (!shell) return;

        var isMobile = function () { return window.innerWidth <= 900; };
        if (!isMobile() && localStorage.getItem('epms.sidebarCollapsed') === '1') {
            shell.classList.add('sidebar-collapsed');
        }

        var toggleBtn = document.getElementById('epmsSidebarToggle');
        if (toggleBtn) {
            toggleBtn.addEventListener('click', function () {
                if (isMobile()) {
                    shell.classList.toggle('mobile-nav-open');
                } else {
                    shell.classList.toggle('sidebar-collapsed');
                    localStorage.setItem('epms.sidebarCollapsed', shell.classList.contains('sidebar-collapsed') ? '1' : '0');
                }
            });
        }

        var backdrop = document.getElementById('epmsSidebarBackdrop');
        if (backdrop) {
            backdrop.addEventListener('click', function () { shell.classList.remove('mobile-nav-open'); });
        }

        var themeBtn = document.getElementById('epmsThemeToggle');
        if (themeBtn) {
            themeBtn.addEventListener('click', function () { theme.toggle(); });
        }

        var notifBtn = document.getElementById('epmsNotifToggle');
        var notifPop = document.getElementById('epmsNotifPopover');
        if (notifBtn && notifPop) {
            notifBtn.addEventListener('click', function (ev) {
                ev.preventDefault();
                ev.stopPropagation();
                var willOpen = notifPop.hidden;
                notifPop.hidden = !willOpen;
                if (willOpen) refreshNotifications(false);
            });
            document.addEventListener('click', function (ev) {
                if (!ev.target.closest('#epmsNotifWrap')) notifPop.hidden = true;
            });
        }

        var currentPath = location.pathname.toLowerCase();
        var openKey = localStorage.getItem('epms.openNavGroup');
        var anyActiveGroup = false;
        var activeTitle = '';
        var activeGroupTitle = '';
        document.querySelectorAll('.epms-nav-group').forEach(function (grp) {
            var gId = grp.getAttribute('data-group') || '';
            var gTitleEl = grp.querySelector('.grp-lbl');
            var gTitle = gTitleEl ? gTitleEl.textContent.trim() : '';
            var hasActive = false;
            grp.querySelectorAll('a').forEach(function (a) {
                var href = (a.getAttribute('href') || '').toLowerCase();
                var lbl = a.querySelector('.lbl');
                if (lbl && !a.getAttribute('title')) a.setAttribute('title', lbl.textContent.trim());
                if (href && (currentPath === href || (href !== '/' && currentPath.indexOf(href + '/') === 0))) {
                    a.classList.add('active');
                    hasActive = true;
                    anyActiveGroup = true;
                    activeGroupTitle = gTitle;
                    activeTitle = lbl ? lbl.textContent.trim() : '';
                }
            });
            if (hasActive) {
                grp.classList.add('has-active');
            }
            if (hasActive || (!anyActiveGroup && openKey && openKey === gId)) {
                grp.classList.add('open');
            }
            var btn = grp.querySelector('.epms-nav-toggle');
            if (btn) {
                btn.addEventListener('click', function () {
                    var willOpen = !grp.classList.contains('open');
                    document.querySelectorAll('.epms-nav-group.open').forEach(function (other) {
                        if (other !== grp) other.classList.remove('open');
                    });
                    if (willOpen) {
                        grp.classList.add('open');
                        localStorage.setItem('epms.openNavGroup', gId);
                    } else {
                        grp.classList.remove('open');
                        localStorage.removeItem('epms.openNavGroup');
                    }
                });
            }
        });
        if (!anyActiveGroup && !document.querySelector('.epms-nav-group.open')) {
            var firstGrp = document.querySelector('.epms-nav-group');
            if (firstGrp) firstGrp.classList.add('open');
        }
        var menuSearchInput = document.getElementById('epmsSidebarMenuSearch');
        if (menuSearchInput) {
            menuSearchInput.addEventListener('input', function () {
                var q = (menuSearchInput.value || '').trim().toLowerCase();
                document.querySelectorAll('.epms-nav-group').forEach(function (grp) {
                    var grpTitle = (grp.querySelector('.grp-lbl')?.textContent || '').toLowerCase();
                    var grpMatches = q && grpTitle.indexOf(q) >= 0;
                    var anyChildVisible = false;
                    grp.querySelectorAll('.epms-nav-items a').forEach(function (a) {
                        var lbl = (a.textContent || '').toLowerCase();
                        var show = !q || grpMatches || lbl.indexOf(q) >= 0;
                        a.style.display = show ? '' : 'none';
                        if (show) anyChildVisible = true;
                    });
                    grp.style.display = (!q || grpMatches || anyChildVisible) ? '' : 'none';
                    if (q && (grpMatches || anyChildVisible)) {
                        grp.classList.add('open');
                    }
                });
            });
        }
        var crumbMod = document.getElementById('epmsCrumbModule');
        if (crumbMod && activeGroupTitle) {
            crumbMod.textContent = activeGroupTitle;
            crumbMod.hidden = false;
            var sep = document.getElementById('epmsCrumbModuleSep');
            if (sep) sep.hidden = false;
        }

        refreshNotifications(false);
    }

    function bindButtons(specs) {
        (specs || []).forEach(function (b) {
            var el = document.getElementById(b.id);
            if (!el) return;
            $(el).dxButton({
                text: b.text,
                icon: b.icon,
                type: b.type || 'normal',
                onClick: b.href ? function () { location.href = b.href; } : b.onClick
            });
        });
    }

    /* Standardized Full-CRUD Grid Factory (New + Edit + Delete + Double-click Edit) */
    function crudGrid(selector, opts) {
        opts = opts || {};
        var gridInst = null;
        var keyField = opts.keyField || 'id';
        var label = opts.entityLabel || 'Record';
        var extra = (opts.extraToolbar || []).slice();

        function reload() {
            if (opts.loadData) {
                opts.loadData().done(function (rows) {
                    if (gridInst) gridInst.option('dataSource', rows || []);
                    if (opts.onLoaded) opts.onLoaded(rows || []);
                });
            } else if (gridInst) {
                gridInst.refresh();
            }
        }

        function selectedRow() {
            return gridInst ? (gridInst.getSelectedRowsData() || [])[0] || null : null;
        }

        function openForm(existing) {
            var resolveFields = typeof opts.fields === 'function' ? opts.fields(existing) : $.Deferred().resolve(opts.fields || []).promise();
            $.when(resolveFields).done(function (fields) {
                var targetId = existing ? existing[keyField] : null;
                var url = existing
                    ? (typeof opts.updateEndpoint === 'function' ? opts.updateEndpoint(existing) : opts.endpoint + '/' + encodeURIComponent(targetId))
                    : (opts.createEndpoint || opts.endpoint);
                openCrud({
                    title: existing ? 'Edit ' + label : 'New ' + label,
                    url: url,
                    method: existing ? (opts.updateMethod || 'PUT') : 'POST',
                    data: existing ? Object.assign({}, existing) : Object.assign({}, opts.defaultData || {}),
                    fields: fields,
                    validate: opts.validate,
                    transform: opts.transform,
                    onSaved: function (r) { reload(); if (opts.onAfterSave) opts.onAfterSave(r); }
                });
            });
        }

        if (opts.canDelete !== false && opts.endpoint) {
            extra.push({
                location: 'before', widget: 'dxButton',
                options: {
                    text: opts.deleteText || 'Delete', icon: 'trash', type: 'danger',
                    onClick: function () {
                        var row = selectedRow();
                        if (!row) { toast('Select a ' + label.toLowerCase() + ' row first.', 'warning'); return; }
                        var display = opts.displayName ? opts.displayName(row) : row[keyField];
                        var delUrl = typeof opts.deleteEndpoint === 'function' ? opts.deleteEndpoint(row) : opts.endpoint + '/' + encodeURIComponent(row[keyField]);
                        confirmAction('Delete ' + label, 'Confirm deleting "' + display + '"?', function () {
                            deleteJson(delUrl).done(function (d) {
                                toast((d && d.deactivated) ? label + ' deactivated.' : label + ' deleted.');
                                reload();
                                if (opts.onAfterDelete) opts.onAfterDelete(row);
                            }).fail(function (xhr) { toast(apiError(xhr), 'error'); });
                        });
                    }
                }
            });
        }
        if (opts.canEdit !== false && opts.endpoint) {
            extra.push({
                location: 'before', widget: 'dxButton',
                options: {
                    text: opts.editText || 'Edit', icon: 'edit',
                    onClick: function () {
                        var row = selectedRow();
                        if (!row) { toast('Select a ' + label.toLowerCase() + ' row first.', 'warning'); return; }
                        openForm(row);
                    }
                }
            });
        }
        if (opts.canCreate !== false && (opts.endpoint || opts.createEndpoint)) {
            extra.push({
                location: 'before', widget: 'dxButton',
                options: { text: opts.newText || ('New ' + label), icon: 'add', type: 'success', onClick: function () { openForm(null); } }
            });
        }

        gridInst = grid(selector, Object.assign({}, opts, {
            extraToolbar: extra,
            onRowDblClick: opts.onRowDblClick || (opts.canEdit !== false && opts.endpoint ? function (e) { if (e.data) openForm(e.data); } : undefined)
        }));
        if (opts.loadData) reload();
        return { grid: gridInst, reload: reload, openForm: openForm };
    }

    function xmlEsc(v) {
        return String(v == null ? '' : v)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    function exportWorkbookXls(sheets, filename) {
        var list = (sheets || []).filter(function (s) { return s && Array.isArray(s.rows); });
        if (!list.length) { toast('No sheets available to export.', 'warning'); return; }
        var xml = '<?xml version="1.0"?>\n<?mso-application progid="Excel.Sheet"?>\n'
            + '<Workbook xmlns="urn:schemas-microsoft-com:office:spreadsheet" '
            + 'xmlns:ss="urn:schemas-microsoft-com:office:spreadsheet">\n'
            + '<Styles>'
            + '<Style ss:ID="hdr"><Font ss:Bold="1" ss:Color="#FFFFFF"/><Interior ss:Color="#16A34A" ss:Pattern="Solid"/></Style>'
            + '<Style ss:ID="cell"><Alignment ss:Vertical="Center"/></Style>'
            + '</Styles>\n';
        list.forEach(function (sheet, idx) {
            var name = String(sheet.name || ('Sheet' + (idx + 1))).replace(/[\\/?*\[\]:]/g, ' ').slice(0, 31);
            var rows = sheet.rows.length ? sheet.rows : [{ Note: 'No records available' }];
            var cols = Object.keys(rows[0]);
            xml += '<Worksheet ss:Name="' + xmlEsc(name) + '"><Table>\n';
            cols.forEach(function () { xml += '<Column ss:AutoFitWidth="1" ss:Width="135"/>'; });
            xml += '<Row>';
            cols.forEach(function (c) { xml += '<Cell ss:StyleID="hdr"><Data ss:Type="String">' + xmlEsc(c) + '</Data></Cell>'; });
            xml += '</Row>\n';
            rows.forEach(function (r) {
                xml += '<Row>';
                cols.forEach(function (c) {
                    var val = r[c];
                    var isNum = typeof val === 'number' && !isNaN(val);
                    xml += '<Cell ss:StyleID="cell"><Data ss:Type="' + (isNum ? 'Number' : 'String') + '">' + xmlEsc(val == null ? '' : val) + '</Data></Cell>';
                });
                xml += '</Row>\n';
            });
            xml += '</Table></Worksheet>\n';
        });
        xml += '</Workbook>';
        var outName = (filename || 'EPMS_Executive_Report') + '.xls';
        var a = document.createElement('a');
        a.href = URL.createObjectURL(new Blob([xml], { type: 'application/vnd.ms-excel;charset=utf-8' }));
        a.download = outName;
        a.click();
        URL.revokeObjectURL(a.href);
        toast('Exported Excel report (' + outName + ').');
    }

    function pdfEsc(str) {
        return String(str == null ? '' : str)
            .replace(/[^\x20-\x7E]/g, ' ')
            .replace(/\\/g, '\\\\')
            .replace(/\(/g, '\\(')
            .replace(/\)/g, '\\)');
    }

    function exportStructuredPdf(title, subtitle, sections, filename, opts) {
        opts = opts || {};
        var W = 842, H = 595; // Landscape A4 points
        var companyName = opts.companyName || 'Ethiopian Pharmaceuticals Supply Service (EPSS)';
        var badgeText = opts.badgeText || 'EPMS';
        var badgeSub = opts.badgeSub || 'BSC SUITE';
        var now = new Date();
        var tsLocal = opts.timestampLocal || now.toLocaleString();
        var tsUtc = opts.timestampUtc || now.toISOString().replace('T', ' ').slice(0, 19) + ' UTC';
        var pages = [];
        var cur = [];
        var y = H - 96;

        function startPage(isFirst) {
            cur = [];
            // Top Dark Corporate Accent Bar + Emerald Banner
            cur.push('0.059 0.090 0.165 rg 0 ' + (H - 6) + ' ' + W + ' 6 re f');
            cur.push('0.086 0.639 0.290 rg 0 ' + (H - 72) + ' ' + W + ' 66 re f');
            // White Monogram Seal
            cur.push('1 1 1 rg 32 ' + (H - 58) + ' 56 40 re f');
            cur.push('BT /F2 12 Tf 0.086 0.639 0.290 rg 41 ' + (H - 36) + ' Td (' + pdfEsc(badgeText) + ') Tj ET');
            cur.push('BT /F2 6.2 Tf 0.28 0.33 0.41 rg 40 ' + (H - 49) + ' Td (' + pdfEsc(badgeSub) + ') Tj ET');
            // Company Brand & Title
            cur.push('BT /F2 7.5 Tf 0.84 0.98 0.89 rg 98 ' + (H - 22) + ' Td (' + pdfEsc(companyName.toUpperCase()) + ') Tj ET');
            cur.push('BT /F2 13.5 Tf 1 1 1 rg 98 ' + (H - 39) + ' Td (' + pdfEsc(title || 'EPMS Executive Report') + ') Tj ET');
            cur.push('BT /F1 8 Tf 0.92 0.99 0.94 rg 98 ' + (H - 55) + ' Td (' + pdfEsc(subtitle || '') + ') Tj ET');
            // Right-Aligned Timestamp Header Box
            cur.push('0.055 0.39 0.18 rg ' + (W - 226) + ' ' + (H - 60) + ' 194 44 re f');
            cur.push('0.45 0.90 0.60 RG 0.8 w ' + (W - 226) + ' ' + (H - 60) + ' 194 44 re S');
            cur.push('BT /F2 6.8 Tf 0.78 0.98 0.85 rg ' + (W - 218) + ' ' + (H - 27) + ' Td (GENERATED TIMESTAMP) Tj ET');
            cur.push('BT /F2 8 Tf 1 1 1 rg ' + (W - 218) + ' ' + (H - 39) + ' Td (' + pdfEsc(tsLocal) + ') Tj ET');
            cur.push('BT /F1 6.8 Tf 0.86 0.98 0.90 rg ' + (W - 218) + ' ' + (H - 51) + ' Td (' + pdfEsc(tsUtc) + ') Tj ET');

            y = H - 90;
            if (isFirst && Array.isArray(opts.summaryCards) && opts.summaryCards.length) {
                var cards = opts.summaryCards.slice(0, 6);
                var usable = W - 64;
                var gap = 8;
                var cardW = (usable - gap * (cards.length - 1)) / cards.length;
                cards.forEach(function (card, idx) {
                    var cx = 32 + idx * (cardW + gap);
                    cur.push('0.969 0.980 0.992 rg ' + cx.toFixed(1) + ' ' + (y - 34) + ' ' + cardW.toFixed(1) + ' 36 re f');
                    cur.push('0.84 0.88 0.92 RG 0.7 w ' + cx.toFixed(1) + ' ' + (y - 34) + ' ' + cardW.toFixed(1) + ' 36 re S');
                    cur.push('BT /F2 6.8 Tf 0.39 0.45 0.55 rg ' + (cx + 8).toFixed(1) + ' ' + (y - 10) + ' Td (' + pdfEsc(String(card.label || '').toUpperCase()) + ') Tj ET');
                    cur.push('BT /F2 11.5 Tf 0.06 0.09 0.16 rg ' + (cx + 8).toFixed(1) + ' ' + (y - 26) + ' Td (' + pdfEsc(String(card.value == null ? '' : card.value)) + ') Tj ET');
                });
                y -= 50;
            }
        }
        function nextPageIfNeeded(needed) {
            if (y - needed < 42) {
                pages.push(cur.join('\n'));
                startPage(false);
            }
        }
        startPage(true);

        (sections || []).forEach(function (sec) {
            nextPageIfNeeded(48);
            cur.push('BT /F2 10.5 Tf 0.06 0.09 0.16 rg 32 ' + y + ' Td (' + pdfEsc(sec.heading || '') + ') Tj ET');
            y -= 15;
            var cols = sec.columns || [];
            var rows = sec.rows || [];
            var usableW = W - 64;
            var colW = cols.length ? usableW / cols.length : usableW;
            // Table Header
            cur.push('0.082 0.502 0.239 rg 32 ' + (y - 13) + ' ' + usableW + ' 17 re f');
            cols.forEach(function (c, idx) {
                var x = 36 + idx * colW;
                var maxChars = Math.max(8, Math.floor((colW - 6) / 4.6));
                cur.push('BT /F2 7.8 Tf 1 1 1 rg ' + x.toFixed(1) + ' ' + (y - 8) + ' Td (' + pdfEsc(String(c).slice(0, maxChars)) + ') Tj ET');
            });
            y -= 18;
            rows.forEach(function (r, rIdx) {
                nextPageIfNeeded(16);
                if (rIdx % 2 === 0) {
                    cur.push('0.965 0.976 0.988 rg 32 ' + (y - 11) + ' ' + usableW + ' 15 re f');
                }
                cols.forEach(function (c, idx) {
                    var x = 36 + idx * colW;
                    var raw = Array.isArray(r) ? r[idx] : r[c];
                    var maxChars = Math.max(8, Math.floor((colW - 6) / 4.35));
                    cur.push('BT /F1 7.6 Tf 0.12 0.16 0.23 rg ' + x.toFixed(1) + ' ' + (y - 7) + ' Td (' + pdfEsc(String(raw == null ? '' : raw).slice(0, maxChars)) + ') Tj ET');
                });
                y -= 15;
            });
            y -= 14;
        });

        pages.push(cur.join('\n'));
        // Build PDF 1.4 objects
        var objects = [];
        function addObj(body) { objects.push(body); return objects.length; }
        var catalogId = addObj(''); // 1
        var pagesId = addObj('');   // 2
        var f1Id = addObj('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'); // 3
        var f2Id = addObj('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>'); // 4
        var pageIds = [];
        pages.forEach(function (streamContent, idx) {
            var footerLeft = companyName + ' · Confidential Executive Report';
            var footerRight = 'Generated: ' + tsLocal + '  |  Page ' + (idx + 1) + ' of ' + pages.length;
            var footer = '\n0.88 0.91 0.94 RG 0.5 w 32 30 m ' + (W - 32) + ' 30 l S'
                + '\nBT /F1 7.2 Tf 0.45 0.50 0.58 rg 32 18 Td (' + pdfEsc(footerLeft) + ') Tj ET'
                + '\nBT /F1 7.2 Tf 0.45 0.50 0.58 rg ' + (W - 235) + ' 18 Td (' + pdfEsc(footerRight) + ') Tj ET';
            var fullStream = streamContent + footer;
            var contentId = addObj('<< /Length ' + fullStream.length + ' >>\nstream\n' + fullStream + '\nendstream');
            var pId = addObj('<< /Type /Page /Parent ' + pagesId + ' 0 R /MediaBox [0 0 ' + W + ' ' + H + '] /Resources << /Font << /F1 ' + f1Id + ' 0 R /F2 ' + f2Id + ' 0 R >> >> /Contents ' + contentId + ' 0 R >>');
            pageIds.push(pId);
        });
        objects[catalogId - 1] = '<< /Type /Catalog /Pages ' + pagesId + ' 0 R >>';
        objects[pagesId - 1] = '<< /Type /Pages /Kids [' + pageIds.map(function (id) { return id + ' 0 R'; }).join(' ') + '] /Count ' + pageIds.length + ' >>';

        var pdf = '%PDF-1.4\n';
        var offsets = [0];
        objects.forEach(function (objBody, idx) {
            offsets.push(pdf.length);
            pdf += (idx + 1) + ' 0 obj\n' + objBody + '\nendobj\n';
        });
        var xrefStart = pdf.length;
        pdf += 'xref\n0 ' + (objects.length + 1) + '\n0000000000 65535 f \n';
        for (var i = 1; i < offsets.length; i++) {
            pdf += String(offsets[i]).padStart(10, '0') + ' 00000 n \n';
        }
        pdf += 'trailer\n<< /Size ' + (objects.length + 1) + ' /Root ' + catalogId + ' 0 R >>\nstartxref\n' + xrefStart + '\n%%EOF';

        var outName = (filename || 'EPMS_Executive_Report') + '.pdf';
        var a = document.createElement('a');
        a.href = URL.createObjectURL(new Blob([pdf], { type: 'application/pdf' }));
        a.download = outName;
        a.click();
        URL.revokeObjectURL(a.href);
        toast('Generated branded PDF report (' + outName + ').');
    }

    function createExportToolbar(selector, opts) {
        opts = opts || {};
        var host = $(selector).empty();
        var scopes = [
            { id: 'full', text: 'Full Executive Pack (BSC + Cascade)', icon: 'doc' },
            { id: 'scorecard', text: 'Balanced Scorecard Only', icon: 'chart' },
            { id: 'cascade', text: 'Cascaded Metrics Matrix Only', icon: 'hierarchy' }
        ];
        var currentScope = opts.scope || 'full';
        var wrap = $('<div class="epms-dx-export-bar" role="toolbar" aria-label="DevExpress Export Toolbar">').appendTo(host);
        var scopeHolder = $('<div>').appendTo(wrap);
        var xlsHolder = $('<div>').appendTo(wrap);
        var pdfHolder = $('<div>').appendTo(wrap);

        scopeHolder.dxDropDownButton({
            text: (scopes.find(function (s) { return s.id === currentScope; }) || scopes[0]).text,
            icon: 'export',
            dropDownOptions: { width: 280 },
            items: scopes,
            displayExpr: 'text',
            keyExpr: 'id',
            onItemClick: function (e) {
                currentScope = e.itemData.id;
                scopeHolder.dxDropDownButton('instance').option('text', e.itemData.text);
            }
        });
        xlsHolder.dxButton({
            text: 'Export Excel',
            icon: 'exportxlsx',
            type: 'normal',
            onClick: function () { if (opts.onExportExcel) opts.onExportExcel(currentScope); }
        });
        pdfHolder.dxButton({
            text: 'Export PDF',
            icon: 'exportpdf',
            type: 'success',
            onClick: function () { if (opts.onExportPdf) opts.onExportPdf(currentScope); }
        });
        return wrap;
    }

    return {
        esc: esc, apiError: apiError, toast: toast, postJson: postJson, getJson: getJson, putJson: putJson, deleteJson: deleteJson,
        headers: antiForgeryHeaders, statusBadge: statusBadge, ragBadge: ragBadge, riskBadge: riskBadge,
        theme: theme, openCrud: openCrud, grid: grid, crudGrid: crudGrid, tree: tree, chart: chart,
        gauge: gauge, linearGauge: linearGauge, barGauge: barGauge,
        progress: progress, pivot: pivot, gantt: gantt, scheduler: scheduler, toolbar: toolbar, tabs: tabs,
        openDetail: openDetail, openWorkflowHistory: openWorkflowHistory, bindButtons: bindButtons,
        confirmAction: confirmAction, exportRowsCsv: exportRowsCsv,
        exportWorkbookXls: exportWorkbookXls, exportStructuredPdf: exportStructuredPdf, createExportToolbar: createExportToolbar,
        lookupItems: lookupItems, fillSelect: fillSelect, lookupSelectBox: lookupSelectBox, pickLookup: pickLookup,
        savedViews: savedViews, bindGlobalSearch: bindGlobalSearch, refreshNotifications: refreshNotifications, initShell: initShell
    };
})();

if ('serviceWorker' in navigator) {
    window.addEventListener('load', function () { navigator.serviceWorker.register('/sw.js').catch(function () { }); });
}
window.epmsOffline = (function () {
    var KEY = 'epmsOfflineQueue';
    function loadQueue() { try { return JSON.parse(localStorage.getItem(KEY) || '[]'); } catch (e) { return []; } }
    function saveQueue(q) { localStorage.setItem(KEY, JSON.stringify(q)); }
    function enqueue(url, payload) { var q = loadQueue(); q.push({ url: url, payload: payload, at: new Date().toISOString() }); saveQueue(q); return q.length; }
    function flush() {
        var q = loadQueue(); if (!q.length) return Promise.resolve(0);
        var chain = Promise.resolve();
        q.forEach(function (item) {
            chain = chain.then(function () {
                return window.epms.postJson(item.url, item.payload, 'POST').then(function () {
                    var rest = loadQueue().filter(function (x) { return x !== item; });
                    saveQueue(rest);
                });
            });
        });
        return chain.then(function () { return q.length; });
    }
    window.addEventListener('online', function () { flush().then(function (n) { if (n) window.epms.toast('Synced ' + n + ' queued item(s).'); }); });
    return { enqueue: enqueue, flush: flush, count: function () { return loadQueue().length; } };
})();

(function () {
    var _origPostJson = window.epms.postJson;
    window.epms.postJson = function (url, payload, method) {
        if (!navigator.onLine && (!method || method === 'POST') && url.indexOf('/actuals') > -1) {
            var n = window.epmsOffline.enqueue(url, payload);
            window.epms.toast('Offline — actual queued (' + n + ' pending). Will sync automatically.', 'warning');
            return $.Deferred().resolve({ queued: true }).promise();
        }
        return _origPostJson(url, payload, method);
    };
})();

/* ---------- Global Filtering Bar (DevExtreme dxToolbar Parity) ---------- */
(function () {
    if (!window.epms) return;
    var STORAGE_KEY = 'epms.globalFilters.v1';
    var EVENT_NAME = 'epms:global-filter-changed';

    var DEFAULTS = {
        businessUnit: 'ALL',
        datePreset: 'ALL',
        dateFrom: '',
        dateTo: '',
        riskSeverity: 'ALL'
    };

    var DATE_PRESETS = [
        { id: 'ALL', label: 'All Dates', from: '', to: '' },
        { id: 'Q1_FY26', label: 'Q1 FY26', from: '2025-07-01', to: '2025-09-30' },
        { id: 'Q2_FY26', label: 'Q2 FY26', from: '2025-10-01', to: '2025-12-31' },
        { id: 'H1_FY26', label: 'H1 FY26', from: '2025-07-01', to: '2025-12-31' },
        { id: 'FY26', label: 'Full FY26', from: '2025-07-01', to: '2026-06-30' },
        { id: 'CUSTOM', label: 'Custom Range', from: null, to: null }
    ];

    var SEVERITY_ITEMS = [
        { id: 'ALL', label: 'All Risk Severities' },
        { id: 'CRITICAL', label: 'Critical' },
        { id: 'HIGH', label: 'High' },
        { id: 'MODERATE', label: 'Moderate' },
        { id: 'LOW', label: 'Low' }
    ];

    function normalizeState(raw) {
        var s = Object.assign({}, DEFAULTS, raw || {});
        if (!s.businessUnit) s.businessUnit = 'ALL';
        if (!s.datePreset) s.datePreset = 'ALL';
        if (!s.riskSeverity) s.riskSeverity = 'ALL';
        s.dateFrom = s.dateFrom ? String(s.dateFrom).slice(0, 10) : '';
        s.dateTo = s.dateTo ? String(s.dateTo).slice(0, 10) : '';
        return s;
    }

    function toIsoDate(val) {
        if (!val) return '';
        if (typeof val === 'string') return val.slice(0, 10);
        if (val instanceof Date && !isNaN(val.getTime())) {
            var y = val.getFullYear();
            var m = String(val.getMonth() + 1).padStart(2, '0');
            var d = String(val.getDate()).padStart(2, '0');
            return y + '-' + m + '-' + d;
        }
        return '';
    }

    function getGlobalFilters() {
        try {
            var raw = localStorage.getItem(STORAGE_KEY);
            return raw ? normalizeState(JSON.parse(raw)) : normalizeState(DEFAULTS);
        } catch (e) {
            return normalizeState(DEFAULTS);
        }
    }

    function countActive(state) {
        var s = state || getGlobalFilters();
        var n = 0;
        if (s.businessUnit && s.businessUnit !== 'ALL') n++;
        if (s.dateFrom || s.dateTo || (s.datePreset && s.datePreset !== 'ALL')) n++;
        if (s.riskSeverity && s.riskSeverity !== 'ALL') n++;
        return n;
    }

    function setGlobalFilters(next) {
        var merged = normalizeState(Object.assign({}, getGlobalFilters(), next || {}));
        try { localStorage.setItem(STORAGE_KEY, JSON.stringify(merged)); } catch (e) { }
        window.dispatchEvent(new CustomEvent(EVENT_NAME, { detail: merged }));
        return merged;
    }

    function resetGlobalFilters() {
        return setGlobalFilters(DEFAULTS);
    }

    function onGlobalFilterChange(cb) {
        if (typeof cb !== 'function') return function () { };
        var handler = function (ev) { cb(ev && ev.detail ? ev.detail : getGlobalFilters()); };
        window.addEventListener(EVENT_NAME, handler);
        return function () { window.removeEventListener(EVENT_NAME, handler); };
    }

    function matchesGlobalFilter(row, opts) {
        if (!row) return true;
        opts = opts || {};
        var f = getGlobalFilters();
        if (f.businessUnit && f.businessUnit !== 'ALL') {
            var uVal = String(row[opts.unitField || 'unitName'] || row.unitId || row.department || row.ownerUnit || '').toLowerCase();
            var target = String(f.businessUnit).toLowerCase();
            if (uVal && uVal.indexOf(target) === -1 && target.indexOf(uVal) === -1) return false;
        }
        if (f.dateFrom || f.dateTo) {
            var rawDate = row[opts.dateField || 'date'] || row.finalizedAt || row.dueDate || row.periodStart || '';
            var d = rawDate ? String(rawDate).slice(0, 10) : '';
            if (d) {
                if (f.dateFrom && d < f.dateFrom) return false;
                if (f.dateTo && d > f.dateTo) return false;
            }
        }
        if (f.riskSeverity && f.riskSeverity !== 'ALL') {
            var sev = String(row[opts.severityField || 'riskSeverity'] || row.severity || '').toUpperCase();
            if (!sev && row.score != null && !isNaN(Number(row.score))) {
                var sc = Number(row.score);
                sev = sc < 78 ? 'CRITICAL' : sc < 84 ? 'HIGH' : sc < 90 ? 'MODERATE' : 'LOW';
            }
            if (sev && sev !== f.riskSeverity) return false;
        }
        return true;
    }

    function initGlobalFilterBar(selector) {
        var $el = $(selector);
        if (!$el.length || !$.fn.dxToolbar) return null;

        var state = getGlobalFilters();
        var suppress = false;
        var unitBox = null;
        var presetBox = null;
        var fromBox = null;
        var toBox = null;
        var sevBox = null;
        var badgeEl = null;

        function updateBadge(s) {
            if (!badgeEl) return;
            var n = countActive(s);
            if (n > 0) {
                badgeEl.text(n + ' active').show();
            } else {
                badgeEl.hide();
            }
        }

        var unitItems = [{ id: 'ALL', label: 'All Business Units' }];
        var toolbar = $el.dxToolbar({
            multiline: true,
            items: [
                {
                    location: 'before',
                    template: function () {
                        var wrap = $('<div style="display:flex;align-items:center;gap:6px;padding-right:6px;font-size:12px;font-weight:600;color:var(--epms-muted,#475569);">');
                        wrap.append($('<i class="dx-icon filter">'));
                        wrap.append($('<span>').text('Filters'));
                        badgeEl = $('<span class="badge green" style="display:none;font-size:10.5px;padding:2px 6px;">').appendTo(wrap);
                        updateBadge(state);
                        return wrap;
                    }
                },
                {
                    location: 'before',
                    widget: 'dxSelectBox',
                    options: {
                        items: unitItems,
                        displayExpr: 'label',
                        valueExpr: 'id',
                        value: state.businessUnit,
                        searchEnabled: true,
                        width: 210,
                        placeholder: 'Business Unit',
                        elementAttr: { 'aria-label': 'Filter by Business Unit' },
                        onInitialized: function (e) { unitBox = e.component; },
                        onValueChanged: function (e) {
                            if (suppress) return;
                            state = setGlobalFilters({ businessUnit: e.value || 'ALL' });
                            updateBadge(state);
                        }
                    }
                },
                {
                    location: 'before',
                    widget: 'dxSelectBox',
                    options: {
                        items: DATE_PRESETS,
                        displayExpr: 'label',
                        valueExpr: 'id',
                        value: state.datePreset,
                        width: 140,
                        placeholder: 'Date Range',
                        elementAttr: { 'aria-label': 'Date Range Preset' },
                        onInitialized: function (e) { presetBox = e.component; },
                        onValueChanged: function (e) {
                            if (suppress) return;
                            var presetId = e.value || 'ALL';
                            var match = DATE_PRESETS.filter(function (p) { return p.id === presetId; })[0];
                            if (match && match.from !== null) {
                                suppress = true;
                                if (fromBox) fromBox.option('value', match.from || null);
                                if (toBox) toBox.option('value', match.to || null);
                                suppress = false;
                                state = setGlobalFilters({ datePreset: presetId, dateFrom: match.from, dateTo: match.to });
                            } else {
                                state = setGlobalFilters({ datePreset: presetId });
                            }
                            updateBadge(state);
                        }
                    }
                },
                {
                    location: 'before',
                    widget: 'dxDateBox',
                    options: {
                        type: 'date',
                        displayFormat: 'yyyy-MM-dd',
                        useMaskBehavior: true,
                        showClearButton: true,
                        width: 132,
                        placeholder: 'From',
                        value: state.dateFrom || null,
                        elementAttr: { 'aria-label': 'Date From' },
                        onInitialized: function (e) { fromBox = e.component; },
                        onValueChanged: function (e) {
                            if (suppress) return;
                            var iso = toIsoDate(e.value);
                            suppress = true;
                            if (presetBox) presetBox.option('value', 'CUSTOM');
                            suppress = false;
                            state = setGlobalFilters({ datePreset: 'CUSTOM', dateFrom: iso });
                            updateBadge(state);
                        }
                    }
                },
                {
                    location: 'before',
                    widget: 'dxDateBox',
                    options: {
                        type: 'date',
                        displayFormat: 'yyyy-MM-dd',
                        useMaskBehavior: true,
                        showClearButton: true,
                        width: 132,
                        placeholder: 'To',
                        value: state.dateTo || null,
                        elementAttr: { 'aria-label': 'Date To' },
                        onInitialized: function (e) { toBox = e.component; },
                        onValueChanged: function (e) {
                            if (suppress) return;
                            var iso = toIsoDate(e.value);
                            suppress = true;
                            if (presetBox) presetBox.option('value', 'CUSTOM');
                            suppress = false;
                            state = setGlobalFilters({ datePreset: 'CUSTOM', dateTo: iso });
                            updateBadge(state);
                        }
                    }
                },
                {
                    location: 'before',
                    widget: 'dxSelectBox',
                    options: {
                        items: SEVERITY_ITEMS,
                        displayExpr: 'label',
                        valueExpr: 'id',
                        value: state.riskSeverity,
                        width: 165,
                        placeholder: 'Risk Severity',
                        elementAttr: { 'aria-label': 'Filter by Risk Severity' },
                        onInitialized: function (e) { sevBox = e.component; },
                        onValueChanged: function (e) {
                            if (suppress) return;
                            state = setGlobalFilters({ riskSeverity: e.value || 'ALL' });
                            updateBadge(state);
                        }
                    }
                },
                {
                    location: 'after',
                    widget: 'dxButton',
                    options: {
                        text: 'Reset',
                        icon: 'refresh',
                        stylingMode: 'outlined',
                        hint: 'Reset global filters',
                        onClick: function () {
                            suppress = true;
                            if (unitBox) unitBox.option('value', 'ALL');
                            if (presetBox) presetBox.option('value', 'ALL');
                            if (fromBox) fromBox.option('value', null);
                            if (toBox) toBox.option('value', null);
                            if (sevBox) sevBox.option('value', 'ALL');
                            suppress = false;
                            state = resetGlobalFilters();
                            updateBadge(state);
                        }
                    }
                }
            ]
        }).dxToolbar('instance');

        if (window.epms.lookupItems) {
            window.epms.lookupItems('units').done(function (items) {
                if (!Array.isArray(items) || !unitBox) return;
                var list = [{ id: 'ALL', label: 'All Business Units' }];
                items.forEach(function (i) {
                    var label = (i.code ? i.code + ' · ' : '') + (i.label || i.nameEn || i.id);
                    list.push({ id: i.id, label: label });
                });
                unitBox.option('items', list);
                if (state.businessUnit) {
                    suppress = true;
                    unitBox.option('value', state.businessUnit);
                    suppress = false;
                }
            }).fail(function () { });
        }

        return toolbar;
    }

    window.epms.getGlobalFilters = getGlobalFilters;
    window.epms.setGlobalFilters = setGlobalFilters;
    window.epms.resetGlobalFilters = resetGlobalFilters;
    window.epms.onGlobalFilterChange = onGlobalFilterChange;
    window.epms.matchesGlobalFilter = matchesGlobalFilter;
    window.epms.countActiveGlobalFilters = countActive;
    window.epms.initGlobalFilterBar = initGlobalFilterBar;

    function activeFilterLabel(state) {
        var f = state || getGlobalFilters();
        var parts = [];
        if (f.businessUnit && f.businessUnit !== 'ALL') parts.push('Unit: ' + f.businessUnit);
        else parts.push('Unit: All');
        if (f.dateFrom || f.dateTo) parts.push('Dates: ' + (f.dateFrom || 'Start') + ' to ' + (f.dateTo || 'Now'));
        else if (f.datePreset && f.datePreset !== 'ALL') parts.push('Period: ' + f.datePreset);
        else parts.push('Dates: All');
        if (f.riskSeverity && f.riskSeverity !== 'ALL') parts.push('Risk: ' + f.riskSeverity);
        else parts.push('Risk: All');
        return parts.join(' | ');
    }

    function applyGlobalFilterToArray(rows, opts) {
        var list = Array.isArray(rows) ? rows : [];
        return list.filter(function (r) { return matchesGlobalFilter(r, opts); });
    }

    var _activeDrawerCleanup = null;

    function closeReviewDrawer() {
        if (typeof _activeDrawerCleanup === 'function') {
            var fn = _activeDrawerCleanup;
            _activeDrawerCleanup = null;
            fn();
        }
    }

    function openReviewDrawer(opts) {
        opts = opts || {};
        closeReviewDrawer();

        var overlay = $('<div class="epms-drawer-overlay" role="presentation">').appendTo(document.body);
        var drawer = $('<aside class="epms-side-drawer" role="dialog" aria-modal="true">').attr('aria-label', opts.title || 'Review Drawer').appendTo(overlay);

        var head = $('<div class="epms-drawer-head">').appendTo(drawer);
        var titleWrap = $('<div style="min-width:0">').appendTo(head);
        $('<div class="epms-drawer-kicker">').text(opts.kicker || 'Variance & Approval Review').appendTo(titleWrap);
        $('<h3 class="epms-drawer-title">').text(opts.title || 'Review Item').appendTo(titleWrap);
        if (opts.subtitle) $('<div class="epms-drawer-sub">').text(opts.subtitle).appendTo(titleWrap);
        var closeBtn = $('<button type="button" class="epms-drawer-close" aria-label="Close drawer"><i class="dx-icon close"></i></button>').appendTo(head);

        var body = $('<div class="epms-drawer-body">').appendTo(drawer);

        if (opts.badgeHtml || opts.score != null) {
            var hero = $('<div class="epms-drawer-hero">').appendTo(body);
            if (opts.score != null) {
                $('<div>').html(ragBadge(opts.score)).appendTo(hero);
            }
            if (opts.badgeHtml) {
                $('<div>').html(opts.badgeHtml).appendTo(hero);
            }
            if (opts.deltaText) {
                $('<span class="epms-drawer-delta">').text(opts.deltaText).appendTo(hero);
            }
        }

        if (opts.varianceMetrics && (opts.varianceMetrics.baseline != null || opts.varianceMetrics.target != null || opts.varianceMetrics.actual != null)) {
            var vm = opts.varianceMetrics;
            var unitTxt = vm.unit ? (' ' + vm.unit) : '';
            var fmtNum = function (v) {
                if (v == null || isNaN(Number(v))) return '—';
                var n = Number(v);
                return (Math.round(n * 100) / 100) + unitTxt;
            };
            var hasDiff = vm.actual != null && vm.target != null && !isNaN(Number(vm.actual)) && !isNaN(Number(vm.target));
            var absVar = hasDiff ? (Number(vm.actual) - Number(vm.target)) : null;
            var pctVar = (hasDiff && Number(vm.target) !== 0) ? (absVar / Math.abs(Number(vm.target)) * 100) : null;
            var lowerBetter = String(vm.direction || '').toUpperCase() === 'LOWER_IS_BETTER';
            var favorable = absVar == null ? null : (lowerBetter ? absVar <= 0 : absVar >= 0);

            var vmSec = $('<div class="epms-drawer-section">').appendTo(body);
            $('<h4>').text('Variance & Attainment Summary').appendTo(vmSec);
            var strip = $('<div class="epms-variance-strip">').appendTo(vmSec);
            var addCell = function (lbl, txt, cls) {
                var c = $('<div class="epms-variance-cell">').appendTo(strip);
                $('<div class="v-lbl">').text(lbl).appendTo(c);
                $('<div class="v-val">').addClass(cls || '').text(txt).appendTo(c);
            };
            addCell('Baseline', fmtNum(vm.baseline));
            addCell('Target', fmtNum(vm.target));
            addCell('Actual', fmtNum(vm.actual));
            addCell(
                'Variance',
                absVar == null ? '—' : ((absVar >= 0 ? '+' : '') + (Math.round(absVar * 10) / 10) + (pctVar != null ? (' (' + (pctVar >= 0 ? '+' : '') + pctVar.toFixed(1) + '%)') : '')),
                favorable === true ? 'is-pos' : (favorable === false ? 'is-neg' : '')
            );

            var ratio = vm.scorePct != null
                ? Number(vm.scorePct)
                : (hasDiff && Number(vm.target) !== 0
                    ? (lowerBetter ? (Number(vm.target) / Math.max(0.01, Number(vm.actual)) * 100) : (Number(vm.actual) / Number(vm.target) * 100))
                    : null);
            if (ratio != null && !isNaN(ratio)) {
                var clamped = Math.max(0, Math.min(100, ratio));
                var fillCls = ratio >= 85 ? '' : (ratio >= 70 ? 'is-amber' : 'is-red');
                var track = $('<div class="epms-variance-bar-track">').appendTo(vmSec);
                $('<div class="epms-variance-bar-fill">').addClass(fillCls).css('width', clamped.toFixed(1) + '%').appendTo(track);
                var cap = $('<div class="epms-variance-caption">').appendTo(vmSec);
                $('<span>').text('Polarity: ' + (lowerBetter ? 'Lower is Better' : 'Higher is Better')).appendTo(cap);
                $('<span>').text(ratio.toFixed(1) + '% attainment').appendTo(cap);
            }
        }

        if (Array.isArray(opts.fields) && opts.fields.length) {
            var gridEl = $('<div class="epms-drawer-meta-grid">').appendTo(body);
            opts.fields.forEach(function (fld) {
                var cell = $('<div class="epms-drawer-meta-item">').appendTo(gridEl);
                $('<div class="m-lbl">').text(fld.label || '').appendTo(cell);
                var val = $('<div class="m-val">').appendTo(cell);
                if (fld.html != null) val.html(fld.html);
                else val.text(fld.value == null || fld.value === '' ? '—' : String(fld.value));
            });
        }

        if (typeof opts.renderBody === 'function') {
            var customBox = $('<div class="epms-drawer-section">').appendTo(body);
            opts.renderBody(customBox);
        }

        if (opts.varianceSummary) {
            var vSec = $('<div class="epms-drawer-section">').appendTo(body);
            $('<h4>').text('Variance & Exception Context').appendTo(vSec);
            $('<div class="epms-callout">').text(opts.varianceSummary).appendTo(vSec);
        }

        var trailSec = $('<div class="epms-drawer-section">').appendTo(body);
        $('<h4>').text('Approval & Audit Trail').appendTo(trailSec);
        var trailHost = $('<div class="epms-drawer-trail">').appendTo(trailSec);

        function renderTrail(rows) {
            trailHost.empty();
            var list = Array.isArray(rows) ? rows.slice() : [];
            list.sort(function (a, b) {
                var ta = a.createdAtUtc ? new Date(a.createdAtUtc).getTime() : 0;
                var tb = b.createdAtUtc ? new Date(b.createdAtUtc).getTime() : 0;
                return tb - ta;
            });
            if (!list.length) {
                $('<div class="epms-empty" style="padding:14px">').text('No workflow transitions or ledger audit entries recorded yet for this item.').appendTo(trailHost);
                return;
            }
            list.forEach(function (t) {
                var step = $('<div class="epms-approval-step">').appendTo(trailHost);
                var top = $('<div class="as-top">').appendTo(step);
                $('<span>').html(statusBadge(t.action || t.status || 'RECORDED')).appendTo(top);
                $('<span class="as-time">').text(t.createdAtUtc ? new Date(t.createdAtUtc).toLocaleString() : (t.timestamp || '—')).appendTo(top);
                $('<div class="as-meta">').text(
                    (t.actorUserId || t.actor || 'System') +
                    ((t.fromStep || t.toStep) ? (' · ' + (t.fromStep || 'START') + ' → ' + (t.toStep || 'NEXT')) : '')
                ).appendTo(step);
                if (t.comment || t.note) {
                    $('<div class="as-comment">').text(t.comment || t.note).appendTo(step);
                }
                if (t.sha256) {
                    $('<div class="epms-audit-hash">').text('SHA-256: ' + String(t.sha256).slice(0, 16) + '…').appendTo(step);
                }
            });
        }

        function normalizeAuditRows(res) {
            var arr = (res && Array.isArray(res.data)) ? res.data : (Array.isArray(res) ? res : []);
            return arr.map(function (r) {
                var deltaTxt = r.scoreDelta != null ? ('Delta: ' + r.scoreDelta) : '';
                var commentParts = [];
                if (deltaTxt) commentParts.push(deltaTxt);
                if (r.summary) commentParts.push(r.summary);
                return {
                    action: r.eventType || 'AUDIT_EVENT',
                    actorUserId: r.actorUserId || 'System Ledger',
                    fromStep: r.entityType || 'RECORD',
                    toStep: r.eventSeq != null ? ('Seq #' + r.eventSeq) : 'SEALED',
                    comment: commentParts.join(' · ') || 'Immutable ledger entry recorded.',
                    sha256: r.entrySha256 || '',
                    createdAtUtc: r.createdAtUtc || null
                };
            });
        }

        var wfPromise = opts.workflowInstanceId
            ? $.getJSON('/api/v1/workflows/' + encodeURIComponent(opts.workflowInstanceId) + '/history')
            : null;
        var auditPromise = opts.auditEntityId
            ? $.getJSON('/api/data/audit', {
                skip: 0,
                take: 25,
                filter: JSON.stringify(['entityId', '=', String(opts.auditEntityId)]),
                sort: JSON.stringify([{ selector: 'eventSeq', desc: true }])
            })
            : null;

        if (wfPromise || auditPromise) {
            trailHost.html('<div class="epms-muted" style="font-size:12px;padding:8px">Loading approval &amp; audit trail…</div>');
            var combined = Array.isArray(opts.trailRows) ? opts.trailRows.slice() : [];
            var pending = (wfPromise ? 1 : 0) + (auditPromise ? 1 : 0);
            var finishOne = function () {
                pending -= 1;
                if (pending <= 0) renderTrail(combined);
            };
            if (wfPromise) {
                wfPromise
                    .done(function (rows) { if (Array.isArray(rows)) combined = combined.concat(rows); })
                    .always(finishOne);
            }
            if (auditPromise) {
                auditPromise
                    .done(function (res) { combined = combined.concat(normalizeAuditRows(res)); })
                    .always(finishOne);
            }
        } else {
            renderTrail(opts.trailRows || []);
        }

        var commentEditor = null;
        var rootCauseBox = null;
        if (opts.showComment !== false && (opts.workflowInstanceId || Array.isArray(opts.actions) || opts.onApprove)) {
            var noteSec = $('<div class="epms-drawer-section">').appendTo(body);
            $('<h4>').text('Reviewer Commentary').appendTo(noteSec);
            if (opts.showVarianceReview !== false) {
                var rcWrap = $('<div style="margin-bottom:8px">').appendTo(noteSec);
                rootCauseBox = $('<div>').appendTo(rcWrap).dxSelectBox({
                    dataSource: [
                        { id: 'ON_TARGET', text: 'On Target / Within Tolerance' },
                        { id: 'DATA_DELAY', text: 'Reporting / Data Latency' },
                        { id: 'SUPPLY_CHAIN', text: 'Supply Chain / Logistics Disruption' },
                        { id: 'CAPACITY', text: 'Resource / Hub Capacity Constraint' },
                        { id: 'POLICY_CHANGE', text: 'Policy / Regulatory Mandate Shift' },
                        { id: 'TARGET_CALIBRATION', text: 'Target Calibration Needed' }
                    ],
                    valueExpr: 'id',
                    displayExpr: 'text',
                    placeholder: 'Primary Root Cause (optional)',
                    showClearButton: true,
                    width: '100%'
                }).dxSelectBox('instance');
            }
            commentEditor = $('<div>').appendTo(noteSec).dxTextArea({
                placeholder: 'Enter approval note, variance justification, or return feedback…',
                height: 78,
                autoResizeEnabled: true
            }).dxTextArea('instance');
        }

        var foot = $('<div class="epms-drawer-foot">').appendTo(drawer);

        function cleanup() {
            $(document).off('keydown.epmsDrawer');
            overlay.remove();
        }
        _activeDrawerCleanup = cleanup;

        overlay.on('click', function (ev) { if (ev.target === overlay[0]) closeReviewDrawer(); });
        closeBtn.on('click', closeReviewDrawer);
        $(document).on('keydown.epmsDrawer', function (ev) { if (ev.key === 'Escape') closeReviewDrawer(); });

        function getComment() {
            var txt = commentEditor ? String(commentEditor.option('value') || '').trim() : '';
            var rc = rootCauseBox ? rootCauseBox.option('value') : null;
            if (rc && txt) return '[' + rc + '] ' + txt;
            if (rc && !txt) return '[' + rc + ']';
            return txt;
        }

        if (Array.isArray(opts.actions) && opts.actions.length) {
            opts.actions.forEach(function (act) {
                $('<div>').appendTo(foot).dxButton({
                    text: act.text,
                    icon: act.icon,
                    type: act.type || 'normal',
                    onClick: function () {
                        var comment = getComment();
                        if (act.requireComment && !comment) {
                            toast('Please enter a comment before continuing.', 'warning');
                            return;
                        }
                        if (typeof act.onClick === 'function') {
                            act.onClick(comment, closeReviewDrawer);
                        }
                    }
                });
            });
        } else if (opts.workflowInstanceId) {
            $('<div>').appendTo(foot).dxButton({
                text: 'Approve', icon: 'check', type: 'success',
                onClick: function () {
                    postJson('/api/v1/workflows/' + opts.workflowInstanceId + '/transition', { action: 'APPROVE', comment: getComment() || undefined })
                        .done(function () {
                            toast('Approved successfully.');
                            if (opts.onChanged) opts.onChanged('APPROVE');
                            closeReviewDrawer();
                        }).fail(function (xhr) { toast(apiError(xhr), 'error'); });
                }
            });
            $('<div>').appendTo(foot).dxButton({
                text: 'Return', icon: 'undo',
                onClick: function () {
                    var c = getComment();
                    if (!c) { toast('Enter a return reason in Reviewer Commentary.', 'warning'); return; }
                    postJson('/api/v1/workflows/' + opts.workflowInstanceId + '/transition', { action: 'RETURN', comment: c })
                        .done(function () {
                            toast('Returned for revision.');
                            if (opts.onChanged) opts.onChanged('RETURN');
                            closeReviewDrawer();
                        }).fail(function (xhr) { toast(apiError(xhr), 'error'); });
                }
            });
            $('<div>').appendTo(foot).dxButton({
                text: 'Reject', icon: 'close', type: 'danger',
                onClick: function () {
                    var c = getComment();
                    if (!c) { toast('Enter a rejection reason in Reviewer Commentary.', 'warning'); return; }
                    postJson('/api/v1/workflows/' + opts.workflowInstanceId + '/transition', { action: 'REJECT', comment: c })
                        .done(function () {
                            toast('Workflow item rejected.');
                            if (opts.onChanged) opts.onChanged('REJECT');
                            closeReviewDrawer();
                        }).fail(function (xhr) { toast(apiError(xhr), 'error'); });
                }
            });
        }

        $('<div>').css('margin-left', 'auto').appendTo(foot).dxButton({
            text: 'Close', icon: 'close', stylingMode: 'outlined', onClick: closeReviewDrawer
        });

        requestAnimationFrame(function () { overlay.addClass('is-open'); });
        return { close: closeReviewDrawer, element: drawer };
    }

    function exportBoardPack(opts) {
        opts = opts || {};
        var fmt = String(opts.format || 'pdf').toLowerCase();
        var f = getGlobalFilters();
        var filterTxt = activeFilterLabel(f);
        var stamp = new Date().toISOString().slice(0, 10);
        var baseName = (opts.filename || 'EPMS_Board_Pack') + '_' + stamp;

        if (fmt === 'csv') {
            var rows = Array.isArray(opts.csvRows) ? opts.csvRows : [];
            if (!rows.length && Array.isArray(opts.sections) && opts.sections.length) {
                opts.sections.forEach(function (sec) {
                    var cols = sec.columns || [];
                    (sec.rows || []).forEach(function (r) {
                        var rec = { Section: sec.heading || 'Data', ActiveFilter: filterTxt };
                        cols.forEach(function (c, i) { rec[c] = Array.isArray(r) ? r[i] : r[c]; });
                        rows.push(rec);
                    });
                });
            } else {
                rows = rows.map(function (r) { return Object.assign({ ActiveFilter: filterTxt }, r); });
            }
            if (!rows.length) { toast('No records match the active filter for CSV export.', 'warning'); return; }
            exportRowsCsv(rows, baseName + '.csv');
            return;
        }

        var cards = Array.isArray(opts.summaryCards) ? opts.summaryCards.slice(0, 5) : [];
        cards.push({ label: 'Active Filter Scope', value: countActive(f) > 0 ? (countActive(f) + ' filter(s)') : 'Unfiltered' });
        exportStructuredPdf(
            opts.title || 'EPMS Filter-Aware Executive Board Pack',
            (opts.subtitle ? opts.subtitle + ' | ' : '') + 'Filters: ' + filterTxt,
            opts.sections || [],
            baseName,
            Object.assign({}, opts.pdfOptions || {}, { summaryCards: cards, badgeSub: opts.badgeSub || 'BOARD PACK' })
        );
    }

    window.epms.activeFilterLabel = activeFilterLabel;
    window.epms.applyGlobalFilterToArray = applyGlobalFilterToArray;
    window.epms.openReviewDrawer = openReviewDrawer;
    window.epms.closeReviewDrawer = closeReviewDrawer;
    window.epms.exportBoardPack = exportBoardPack;
})();
