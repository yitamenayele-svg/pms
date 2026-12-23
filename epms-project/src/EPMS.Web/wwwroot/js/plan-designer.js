// Enterprise Strategic Plan Designer — DevExpress 26.1.6 TreeList + ContextMenu + TabPanel + Gantt + Undo/Redo
(function () {
    'use strict';
    var epms = window.epms;
    var cfg = window.epmsPlanDesignerConfig || { canEdit: false, initialCycleId: '' };

    var state = {
        cycleId: cfg.initialCycleId || null,
        activeStatus: 'DRAFT',
        canEdit: !!cfg.canEdit,
        plans: [],
        periods: [],
        nodes: [],
        ganttTasks: [],
        units: [],
        employees: [],
        weightValidation: { valid: true, issues: [], perspectiveWeightSum: 0, tolerancePct: 0.01 },
        selectedNode: null,
        expandedKeys: [],
        ganttVisible: true,
        ganttScale: 'quarter', // year | quarter | month | day
        dirty: false,
        activeTabIndex: 0,
        undoStack: [],
        redoStack: []
    };

    var treeInstance = null;
    var contextMenuInstance = null;
    var tabsInstance = null;
    var toolbarInstance = null;
    var generalFormInstance = null;
    var ganttInstance = null;
    var ganttCollapsedKeys = {};

    function findNodeById(nodeId) {
        return state.nodes.find(function (n) { return n.nodeId === nodeId; }) || null;
    }

    function isPlanLockedForDirectEdit() {
        return state.activeStatus === 'CLOSED';
    }

    function confirmLockedMutationIfNeeded(proceedFn) {
        if (state.activeStatus === 'APPROVED' || state.activeStatus === 'ACTIVE') {
            epms.confirmAction(
                'Modify ' + state.activeStatus + ' Strategic Plan',
                'This plan is currently ' + state.activeStatus + '. Structural or weight edits will be recorded in the audit ledger. Proceed?',
                function () { proceedFn(true); }
            );
            return;
        }
        proceedFn(false);
    }

    function pushUndo(entry) {
        state.undoStack.push(entry);
        if (state.undoStack.length > 30) state.undoStack.shift();
        state.redoStack = [];
        updateToolbarStates();
    }

    function executeUndoRedo(isRedo) {
        var stack = isRedo ? state.redoStack : state.undoStack;
        var opposite = isRedo ? state.undoStack : state.redoStack;
        if (!stack.length) return;
        var item = stack.pop();
        var fn = isRedo ? item.redo : item.undo;
        $.when(fn()).done(function () {
            opposite.push(item);
            epms.toast((isRedo ? 'Redid: ' : 'Undid: ') + item.label);
            loadDesignerTree(state.cycleId);
            updateToolbarStates();
        }).fail(function (xhr) {
            stack.push(item);
            epms.toast(epms.apiError(xhr, 'Could not replay action.'), 'error');
            updateToolbarStates();
        });
    }

    function setDirty(flag) {
        state.dirty = !!flag;
        var el = document.getElementById('statusDirtyFlag');
        if (el) el.hidden = !state.dirty;
        updateToolbarStates();
    }

    function formatTypeTag(nodeType) {
        var map = {
            PLAN: { cls: 'epms-type-plan', label: 'Strategic Plan', icon: 'globe' },
            PERSPECTIVE: { cls: 'epms-type-perspective', label: 'Perspective', icon: 'chart' },
            OBJECTIVE: { cls: 'epms-type-objective', label: 'Objective', icon: 'hierarchy' },
            KPI: { cls: 'epms-type-kpi', label: 'KPI', icon: 'bulletedlist' },
            INITIATIVE: { cls: 'epms-type-initiative', label: 'Initiative', icon: 'folder' }
        };
        var info = map[nodeType] || { cls: 'epms-type-kpi', label: nodeType, icon: 'info' };
        return '<span class="epms-type-tag ' + info.cls + '"><i class="dx-icon ' + info.icon + '"></i>' + epms.esc(info.label) + '</span>';
    }

    function loadLookups() {
        return $.when(
            epms.lookupItems('units').done(function (u) { state.units = u || []; }),
            epms.lookupItems('employees').done(function (e) { state.employees = e || []; })
        );
    }

    function loadDesignerTree(cycleId) {
        var url = '/api/v1/plan-designer/tree' + (cycleId ? '?cycleId=' + encodeURIComponent(cycleId) : '');
        return $.getJSON(url).done(function (res) {
            state.plans = res.plans || [];
            state.cycleId = res.activeCycleId || null;
            state.activeStatus = res.activeStatus || 'DRAFT';
            state.canEdit = !!res.canEdit;
            state.periods = res.periods || [];
            state.nodes = res.nodes || [];
            state.ganttTasks = res.ganttTasks || [];
            state.weightValidation = res.weightValidation || { valid: true, issues: [], perspectiveWeightSum: 0 };

            if (!state.expandedKeys.length && state.nodes.length) {
                state.expandedKeys = state.nodes
                    .filter(function (n) { return n.nodeType === 'PLAN' || n.nodeType === 'PERSPECTIVE'; })
                    .map(function (n) { return n.nodeId; });
            }

            if (state.selectedNode) {
                var refreshed = findNodeById(state.selectedNode.nodeId);
                state.selectedNode = refreshed || (state.nodes[0] || null);
            } else {
                state.selectedNode = state.nodes[0] || null;
            }

            setDirty(false);
            renderStatusBar();
            renderToolbar();
            renderTreeList();
            renderDetailsPanel();
            renderGantt();
        }).fail(function (xhr) {
            epms.toast(epms.apiError(xhr, 'Failed to load Strategic Plan Designer data.'), 'error');
        });
    }

    function renderStatusBar() {
        var plan = state.plans.find(function (p) { return p.id === state.cycleId; });
        var badge = $('#statusPlanBadge');
        if (plan) {
            badge.attr('class', 'badge ' + (plan.status === 'ACTIVE' || plan.status === 'APPROVED' ? 'green' : plan.status === 'CLOSED' ? 'red' : 'blue'))
                .text(plan.code + ' · ' + plan.status);
        } else {
            badge.attr('class', 'badge grey').text('No Plans');
        }

        var wv = state.weightValidation || {};
        var wEl = $('#statusWeightSummary');
        if (wv.valid) {
            wEl.html('<span style="color:var(--epms-green);font-weight:700"><i class="dx-icon check"></i> Weights Balanced</span> (Perspectives: ' + Number(wv.perspectiveWeightSum || 0).toFixed(1) + '%)');
        } else {
            var firstIssue = (wv.issues && wv.issues[0]) ? wv.issues[0] : 'Weight tolerance exceeded.';
            wEl.html('<span style="color:var(--epms-red);font-weight:700"><i class="dx-icon warning"></i> Weight Issue:</span> ' + epms.esc(firstIssue));
        }

        $('#statusSelectionLabel').text(
            state.selectedNode ? (state.selectedNode.nodeType + ': ' + state.selectedNode.code + ' — ' + state.selectedNode.name) : 'No node selected'
        );
    }

    function updateToolbarStates() {
        if (!toolbarInstance) return;
        var sel = state.selectedNode;
        var editable = state.canEdit && !isPlanLockedForDirectEdit();
        toolbarInstance.option('items').forEach(function (it, idx) {
            if (!it.options || !it.options._cmd) return;
            var cmd = it.options._cmd;
            var disabled = false;
            if (cmd === 'undo') disabled = state.undoStack.length === 0 || !editable;
            else if (cmd === 'redo') disabled = state.redoStack.length === 0 || !editable;
            else if (cmd === 'save') disabled = !editable;
            else if (cmd === 'modify' || cmd === 'clone' || cmd === 'delete') disabled = !editable || !sel;
            else if (cmd === 'add' || cmd === 'saveAs') disabled = !state.canEdit;
            toolbarInstance.option('items[' + idx + '].options.disabled', disabled);
        });
    }

    function renderToolbar() {
        var editable = state.canEdit && !isPlanLockedForDirectEdit();
        var items = [
            {
                location: 'before',
                widget: 'dxSelectBox',
                options: {
                    dataSource: state.plans,
                    valueExpr: 'id',
                    displayExpr: function (p) { return p ? (p.code + ' — ' + p.label + ' (' + p.status + ')') : ''; },
                    value: state.cycleId,
                    width: 260,
                    searchEnabled: true,
                    placeholder: 'Select Strategic Plan…',
                    onValueChanged: function (e) {
                        if (e.value && e.value !== state.cycleId) {
                            state.expandedKeys = [];
                            state.selectedNode = null;
                            loadDesignerTree(e.value);
                        }
                    }
                }
            },
            {
                location: 'before',
                widget: 'dxDropDownButton',
                options: {
                    _cmd: 'add',
                    text: 'Add',
                    icon: 'add',
                    type: 'success',
                    disabled: !state.canEdit,
                    items: [
                        { id: 'add-plan', text: 'New Strategic Plan', icon: 'globe' },
                        { id: 'add-perspective', text: 'Add Perspective', icon: 'chart' },
                        { id: 'add-objective', text: 'Add Strategic Objective', icon: 'hierarchy' },
                        { id: 'add-kpi', text: 'Add KPI', icon: 'bulletedlist' },
                        { id: 'add-initiative', text: 'Add Initiative', icon: 'folder' }
                    ],
                    displayExpr: 'text',
                    keyExpr: 'id',
                    onItemClick: function (e) { execCommand(e.itemData.id, state.selectedNode); }
                }
            },
            { location: 'before', widget: 'dxButton', options: { _cmd: 'clone', text: 'Clone', icon: 'copy', disabled: !editable || !state.selectedNode, onClick: function () { execCommand('clone', state.selectedNode); } } },
            { location: 'before', widget: 'dxButton', options: { _cmd: 'modify', text: 'Modify', icon: 'edit', disabled: !editable || !state.selectedNode, onClick: function () { execCommand('modify', state.selectedNode); } } },
            { location: 'before', widget: 'dxButton', options: { _cmd: 'delete', text: 'Delete', icon: 'trash', type: 'danger', disabled: !editable || !state.selectedNode, onClick: function () { execCommand('delete', state.selectedNode); } } },
            { location: 'before', widget: 'dxButton', options: { _cmd: 'undo', hint: 'Undo (Ctrl+Z)', icon: 'undo', disabled: !state.undoStack.length || !editable, onClick: function () { executeUndoRedo(false); } } },
            { location: 'before', widget: 'dxButton', options: { _cmd: 'redo', hint: 'Redo (Ctrl+Y)', icon: 'redo', disabled: !state.redoStack.length || !editable, onClick: function () { executeUndoRedo(true); } } },
            { location: 'after', widget: 'dxButton', options: { text: 'Expand All', icon: 'chevrondown', onClick: function () { execCommand('expand-all', state.selectedNode); } } },
            { location: 'after', widget: 'dxButton', options: { text: 'Collapse All', icon: 'chevronright', onClick: function () { execCommand('collapse-all', state.selectedNode); } } },
            {
                location: 'after',
                widget: 'dxButton',
                options: {
                    text: state.ganttVisible ? 'Hide Gantt' : 'View Gantt',
                    icon: 'clock',
                    type: state.ganttVisible ? 'default' : 'normal',
                    onClick: function () {
                        state.ganttVisible = !state.ganttVisible;
                        $('#ganttSection').toggle(state.ganttVisible);
                        renderToolbar();
                        if (state.ganttVisible) renderGantt();
                    }
                }
            },
            { location: 'after', widget: 'dxButton', options: { text: 'Print', icon: 'print', onClick: function () { window.print(); } } },
            { location: 'after', widget: 'dxButton', options: { _cmd: 'save', text: 'Save', icon: 'save', type: 'default', disabled: !editable, onClick: function () { saveActiveDetailsForm(); } } },
            { location: 'after', widget: 'dxButton', options: { _cmd: 'saveAs', text: 'Save As', icon: 'save', disabled: !state.canEdit, onClick: function () { openSaveAsModal(); } } },
            { location: 'after', widget: 'dxButton', options: { text: 'Review', icon: 'comment', hint: 'Open inline review drawer for selected node', onClick: function () { openNodeReviewDrawer(state.selectedNode); } } },
            {
                location: 'after',
                widget: 'dxDropDownButton',
                options: {
                    text: 'Export',
                    icon: 'exportselected',
                    items: [
                        { id: 'board-pdf', text: 'Filtered Board Pack (PDF)', icon: 'exportpdf' },
                        { id: 'board-csv', text: 'Filtered Board Pack (CSV)', icon: 'exportxlsx' },
                        { id: 'csv', text: 'Export Excel / CSV (.csv)', icon: 'exportxlsx' },
                        { id: 'pdf', text: 'Export PDF / Print View', icon: 'exportpdf' },
                        { id: 'json', text: 'Export Plan Blueprint (.json)', icon: 'doc' }
                    ],
                    displayExpr: 'text',
                    keyExpr: 'id',
                    onItemClick: function (e) {
                        if (e.itemData.id === 'board-pdf' || e.itemData.id === 'board-csv') {
                            exportDesignerBoardPack(e.itemData.id === 'board-csv' ? 'csv' : 'pdf');
                        } else {
                            exportPlan(e.itemData.id);
                        }
                    }
                }
            }
        ];

        if (!toolbarInstance) {
            toolbarInstance = $('#designerToolbar').dxToolbar({ items: items }).dxToolbar('instance');
        } else {
            toolbarInstance.option('items', items);
        }
    }

    function getFilteredNodes() {
        var list = state.nodes || [];
        var gf = epms.getGlobalFilters ? epms.getGlobalFilters() : { businessUnit: 'ALL', dateFrom: '', dateTo: '', riskSeverity: 'ALL' };
        var hasGlobal = (gf.businessUnit && gf.businessUnit !== 'ALL') || gf.dateFrom || gf.dateTo || (gf.riskSeverity && gf.riskSeverity !== 'ALL');
        var badge = $('#statusGlobalFilterBadge');
        if (badge.length) {
            if (hasGlobal && epms.activeFilterLabel) {
                badge.attr('class', 'badge green').text(epms.activeFilterLabel(gf));
            } else {
                badge.attr('class', 'badge blue').text('All Scopes');
            }
        }
        if (!hasGlobal) return list;

        var byId = {};
        list.forEach(function (n) { byId[n.nodeId] = n; });
        var keep = {};
        list.forEach(function (n) {
            if (n.nodeType === 'PLAN') { keep[n.nodeId] = true; return; }
            var ok = true;
            if (gf.businessUnit && gf.businessUnit !== 'ALL') {
                var target = String(gf.businessUnit).toLowerCase();
                var uId = String(n.ownerUnitId || (n.meta && n.meta.ownerUnitId) || '').toLowerCase();
                var uNm = String(n.ownerUnitName || '').toLowerCase();
                if (uId !== target && (!uNm || (uNm.indexOf(target) === -1 && target.indexOf(uNm) === -1))) ok = false;
            }
            if (ok && (gf.dateFrom || gf.dateTo)) {
                var sD = n.startDate ? String(n.startDate).slice(0, 10) : '';
                var eD = n.endDate ? String(n.endDate).slice(0, 10) : '';
                if (gf.dateFrom && eD && eD < gf.dateFrom) ok = false;
                if (gf.dateTo && sD && sD > gf.dateTo) ok = false;
            }
            if (ok && gf.riskSeverity && gf.riskSeverity !== 'ALL') {
                var st = String(n.status || '').toUpperCase();
                var band = (st === 'REJECTED' || st === 'OFF_TRACK' || st === 'CRITICAL') ? 'CRITICAL'
                    : (st === 'AT_RISK' || st === 'RETURNED' || st === 'HIGH') ? 'HIGH'
                    : (st === 'DRAFT' || st === 'PENDING' || st === 'IN_PROGRESS') ? 'MODERATE' : 'LOW';
                if (band !== gf.riskSeverity) ok = false;
            }
            if (ok) {
                var cur = n;
                while (cur && !keep[cur.nodeId]) {
                    keep[cur.nodeId] = true;
                    cur = cur.parentId ? byId[cur.parentId] : null;
                }
            }
        });
        return list.filter(function (n) { return !!keep[n.nodeId]; });
    }

    function openNodeReviewDrawer(node) {
        if (!node) { epms.toast('Select a plan element first.', 'warning'); return; }
        epms.openReviewDrawer({
            kicker: 'Plan Designer · ' + node.nodeType,
            title: (node.code ? node.code + ' — ' : '') + (node.name || 'Element'),
            subtitle: 'Timeline: ' + (node.startDate ? String(node.startDate).slice(0, 10) : '—') + ' → ' + (node.endDate ? String(node.endDate).slice(0, 10) : '—'),
            badgeHtml: epms.statusBadge(node.status || state.activeStatus || 'DRAFT'),
            fields: [
                { label: 'Code', value: node.code },
                { label: 'Type', value: node.nodeType },
                { label: 'Weight %', value: node.weightPct != null ? Number(node.weightPct).toFixed(1) + '%' : '—' },
                { label: 'Owner Unit', value: node.ownerUnitName || 'Enterprise' },
                { label: 'Start Date', value: node.startDate ? String(node.startDate).slice(0, 10) : '—' },
                { label: 'End Date', value: node.endDate ? String(node.endDate).slice(0, 10) : '—' }
            ],
            varianceSummary: node.description || 'Review hierarchy weight balance, timeline boundaries, and approval status.',
            actions: node.entityId && node.nodeType === 'OBJECTIVE' ? [
                { text: 'Open Objective', icon: 'find', type: 'default', onClick: function () { location.href = '/Planning/ObjectiveDetail?id=' + node.entityId; } }
            ] : node.entityId && node.nodeType === 'KPI' ? [
                { text: 'Open KPI', icon: 'find', type: 'default', onClick: function () { location.href = '/Planning/KpiDetail?id=' + node.entityId; } }
            ] : []
        });
    }

    function exportDesignerBoardPack(format) {
        var rows = getFilteredNodes().map(function (n) {
            return {
                Code: n.code || '',
                Name: n.name || '',
                Type: n.nodeType || '',
                OwnerUnit: n.ownerUnitName || 'Enterprise',
                WeightPct: n.weightPct != null ? Number(n.weightPct) : '',
                StartDate: n.startDate ? String(n.startDate).slice(0, 10) : '',
                EndDate: n.endDate ? String(n.endDate).slice(0, 10) : '',
                Status: n.status || ''
            };
        });
        epms.exportBoardPack({
            format: format,
            title: 'EPMS Strategic Plan Designer Board Pack',
            subtitle: 'Plan status: ' + state.activeStatus + ' | Filtered hierarchy elements: ' + rows.length,
            filename: 'EPMS_Plan_Designer_Board_Pack',
            badgeSub: 'PLAN PACK',
            summaryCards: [
                { label: 'Filtered Nodes', value: String(rows.length) },
                { label: 'Plan Status', value: state.activeStatus },
                { label: 'Weights Valid', value: state.weightValidation && state.weightValidation.valid ? 'YES' : 'CHECK' }
            ],
            sections: [{
                heading: '1. Strategic Plan Hierarchy Elements',
                columns: ['Code', 'Name', 'Type', 'OwnerUnit', 'WeightPct', 'StartDate', 'EndDate', 'Status'],
                rows: rows
            }],
            csvRows: rows
        });
    }

    function renderTreeList() {
        var ds = getFilteredNodes().map(function (n) { return Object.assign({}, n); });
        if (!treeInstance) {
            treeInstance = $('#planTreeList').dxTreeList({
                dataSource: ds,
                keyExpr: 'nodeId',
                parentIdExpr: 'parentId',
                expandedRowKeys: state.expandedKeys,
                selectedRowKeys: state.selectedNode ? [state.selectedNode.nodeId] : [],
                showBorders: true,
                showRowLines: true,
                rowAlternationEnabled: true,
                columnAutoWidth: true,
                allowColumnResizing: true,
                scrolling: { mode: 'virtual' },
                height: 490,
                searchPanel: { visible: true, width: 220, placeholder: 'Filter plan hierarchy…' },
                headerFilter: { visible: true },
                sorting: { mode: 'single' },
                selection: { mode: 'single' },
                rowDragging: {
                    allowDropInsideItem: true,
                    allowReordering: true,
                    showDragIcons: true,
                    onDragChange: function (e) {
                        if (!state.canEdit || isPlanLockedForDirectEdit()) { e.cancel = true; return; }
                        var rows = e.component.getVisibleRows();
                        var src = e.itemData;
                        var dst = rows[e.toIndex] ? rows[e.toIndex].data : null;
                        if (!src || !dst || src.nodeId === dst.nodeId) { e.cancel = true; return; }
                        // Strict structural rules
                        if (src.nodeType === 'PLAN' || src.nodeType === 'INITIATIVE') { e.cancel = true; return; }
                        if (src.nodeType === 'PERSPECTIVE' && dst.nodeType !== 'PERSPECTIVE') { e.cancel = true; return; }
                        if (src.nodeType === 'OBJECTIVE' && dst.nodeType !== 'PERSPECTIVE' && !(e.dropInsideItem === false && dst.nodeType === 'OBJECTIVE')) { e.cancel = true; return; }
                        if (src.nodeType === 'KPI' && dst.nodeType !== 'OBJECTIVE' && !(e.dropInsideItem === false && dst.nodeType === 'KPI')) { e.cancel = true; return; }
                        if (src.nodeType === 'KPI') {
                            var srcPid = src.meta && src.meta.perspectiveId;
                            var dstObj = dst.nodeType === 'OBJECTIVE' ? dst : findNodeById(dst.parentId);
                            var dstPid = dstObj && dstObj.parentId ? (findNodeById(dstObj.parentId) || {}).entityId : null;
                            if (srcPid && dstPid && srcPid !== dstPid) { e.cancel = true; return; }
                        }
                    },
                    onReorder: function (e) {
                        var rows = e.component.getVisibleRows();
                        var src = e.itemData;
                        var dst = rows[e.toIndex] ? rows[e.toIndex].data : null;
                        if (!src || !dst) return;

                        var targetParentType = dst.nodeType;
                        var targetParentId = dst.entityId;
                        if (src.nodeType === 'PERSPECTIVE') {
                            targetParentType = 'PLAN';
                            targetParentId = state.cycleId;
                        } else if (src.nodeType === 'OBJECTIVE' && dst.nodeType === 'OBJECTIVE') {
                            var parentP = findNodeById(dst.parentId);
                            targetParentType = 'PERSPECTIVE';
                            targetParentId = parentP ? parentP.entityId : null;
                        } else if (src.nodeType === 'KPI' && dst.nodeType === 'KPI') {
                            var parentO = findNodeById(dst.parentId);
                            targetParentType = 'OBJECTIVE';
                            targetParentId = parentO ? parentO.entityId : null;
                        }
                        if (!targetParentId) return;

                        confirmLockedMutationIfNeeded(function (confirmed) {
                            epms.postJson('/api/v1/plan-designer/nodes/move', {
                                cycleId: state.cycleId,
                                nodeType: src.nodeType,
                                entityId: src.entityId,
                                targetParentType: targetParentType,
                                targetParentId: targetParentId,
                                targetOrderIndex: e.toIndex,
                                autoRebalanceWeights: false,
                                confirmLockedPlanEdit: confirmed,
                                rowVersionBase64: src.rowVersionBase64
                            }).done(function () {
                                epms.toast('Moved ' + src.code + ' successfully.');
                                loadDesignerTree(state.cycleId);
                            }).fail(function (xhr) {
                                epms.toast(epms.apiError(xhr, 'Move failed.'), 'error');
                            });
                        });
                    }
                },
                onRowExpanded: function (e) {
                    if (state.expandedKeys.indexOf(e.key) < 0) state.expandedKeys.push(e.key);
                },
                onRowCollapsed: function (e) {
                    state.expandedKeys = state.expandedKeys.filter(function (k) { return k !== e.key; });
                },
                onSelectionChanged: function (e) {
                    var row = (e.selectedRowsData && e.selectedRowsData[0]) || null;
                    state.selectedNode = row;
                    renderStatusBar();
                    updateToolbarStates();
                    renderDetailsPanel();
                    syncGanttSelection(row ? row.nodeId : null);
                },
                onContextMenuPreparing: function (e) {
                    if (e.row && e.row.rowType === 'data' && e.row.data) {
                        e.component.selectRows([e.row.data.nodeId], false);
                        state.selectedNode = e.row.data;
                        e.items = buildContextMenuItems(e.row.data);
                    }
                },
                columns: [
                    {
                        dataField: 'name',
                        caption: 'Name',
                        minWidth: 230,
                        cellTemplate: function (cell, info) {
                            var d = info.data;
                            var wrap = $('<div style="display:flex;align-items:center;gap:6px;min-width:0">');
                            var icons = { PLAN: 'globe', PERSPECTIVE: 'chart', OBJECTIVE: 'hierarchy', KPI: 'bulletedlist', INITIATIVE: 'folder' };
                            wrap.append($('<i class="dx-icon ' + (icons[d.nodeType] || 'doc') + '" style="opacity:.75">'));
                            wrap.append($('<span style="font-weight:700;font-size:11.5px;color:var(--epms-muted)">').text(d.code));
                            wrap.append($('<span style="font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">').text(d.name));
                            if (d.isInheritedConfig && !d.isLocallyOverridden) {
                                wrap.append($('<span class="badge grey" title="Inherited from parent plan">Inherited</span>'));
                            }
                            cell.append(wrap);
                        }
                    },
                    {
                        dataField: 'nodeType',
                        caption: 'Type',
                        width: 120,
                        cellTemplate: function (cell, info) { cell.html(formatTypeTag(info.value)); }
                    },
                    {
                        dataField: 'weightPct',
                        caption: 'Weight (%)',
                        width: 92,
                        alignment: 'right',
                        dataType: 'number',
                        cellTemplate: function (cell, info) {
                            var v = Number(info.value || 0).toFixed(1) + '%';
                            var s = $('<span class="epms-tabular" style="font-weight:700">').text(v);
                            if (info.data.nodeType !== 'PLAN' && Number(info.value || 0) <= 0) s.css('color', 'var(--epms-red)');
                            cell.append(s);
                        }
                    },
                    { dataField: 'ownerName', caption: 'Owner', width: 145 },
                    {
                        dataField: 'status',
                        caption: 'Status',
                        width: 105,
                        cellTemplate: function (cell, info) { cell.html(epms.statusBadge(info.value)); }
                    }
                ]
            }).dxTreeList('instance');
        } else {
            treeInstance.option('dataSource', ds);
            treeInstance.option('expandedRowKeys', state.expandedKeys);
            if (state.selectedNode) treeInstance.selectRows([state.selectedNode.nodeId], false);
        }

        // Also bind explicit dxContextMenu on rows for reliable custom menu triggering
        if (!contextMenuInstance) {
            contextMenuInstance = $('#planTreeContextMenu').dxContextMenu({
                target: '#planTreeList .dx-treelist-rowsview',
                dataSource: [],
                onShowing: function (e) {
                    var rowEl = $(e.jQEvent && e.jQEvent.target).closest('tr.dx-data-row');
                    var rowIndex = rowEl.attr('aria-rowindex');
                    var vis = treeInstance ? treeInstance.getVisibleRows() : [];
                    var targetNode = state.selectedNode;
                    if (rowIndex && vis[Number(rowIndex) - 1]) targetNode = vis[Number(rowIndex) - 1].data;
                    if (!targetNode) { e.cancel = true; return; }
                    treeInstance.selectRows([targetNode.nodeId], false);
                    state.selectedNode = targetNode;
                    e.component.option('dataSource', buildContextMenuItems(targetNode));
                },
                onItemClick: function (e) {
                    if (e.itemData && e.itemData._action) execCommand(e.itemData._action, state.selectedNode);
                }
            }).dxContextMenu('instance');
        }
    }

    function buildContextMenuItems(node) {
        if (!node) return [];
        var editable = state.canEdit && !isPlanLockedForDirectEdit();
        var item = function (text, icon, action, opts) {
            opts = opts || {};
            return {
                text: text,
                icon: icon,
                _action: action,
                beginGroup: !!opts.sep,
                disabled: opts.requireEdit ? !editable : !!opts.disabled
            };
        };

        if (node.nodeType === 'PLAN') {
            return [
                item('Add Perspective', 'add', 'add-perspective', { requireEdit: true }),
                item('Modify Plan', 'edit', 'modify', { requireEdit: true }),
                item('Clone Plan', 'copy', 'clone', { requireEdit: !state.canEdit ? false : false, disabled: !state.canEdit }),
                item('View Details', 'info', 'view-details', { sep: true }),
                item('Configure Settings', 'preferences', 'open-settings'),
                item('Expand All', 'chevrondown', 'expand-all', { sep: true }),
                item('Collapse All', 'chevronright', 'collapse-all'),
                item('Delete Plan', 'trash', 'delete', { sep: true, requireEdit: true })
            ];
        }
        if (node.nodeType === 'PERSPECTIVE') {
            return [
                item('Add Objective', 'add', 'add-objective', { requireEdit: true }),
                item('Modify Perspective', 'edit', 'modify', { requireEdit: true }),
                item('Clone Perspective', 'copy', 'clone', { requireEdit: true }),
                item('Move Up', 'arrowup', 'move-up', { sep: true, requireEdit: true }),
                item('Move Down', 'arrowdown', 'move-down', { requireEdit: true }),
                item('Assign Owner', 'user', 'assign-owner', { sep: true, requireEdit: true }),
                item('Configure Weight', 'equal', 'configure-weight', { requireEdit: true }),
                item('View Details', 'info', 'view-details', { sep: true }),
                item('Delete Perspective', 'trash', 'delete', { sep: true, requireEdit: true })
            ];
        }
        if (node.nodeType === 'OBJECTIVE') {
            return [
                item('Add KPI', 'add', 'add-kpi', { requireEdit: true }),
                item('Add Initiative', 'folder', 'add-initiative', { requireEdit: true }),
                item('Modify Objective', 'edit', 'modify', { sep: true, requireEdit: true }),
                item('Clone Objective', 'copy', 'clone', { requireEdit: true }),
                item('Move Up', 'arrowup', 'move-up', { sep: true, requireEdit: true }),
                item('Move Down', 'arrowdown', 'move-down', { requireEdit: true }),
                item('Assign Responsible Person', 'user', 'assign-owner', { sep: true, requireEdit: true }),
                item('Configure Weight', 'equal', 'configure-weight', { requireEdit: true }),
                item('Configure Targets', 'chart', 'open-kpis-tab'),
                item('View Details', 'info', 'view-details', { sep: true }),
                item('Delete Objective', 'trash', 'delete', { sep: true, requireEdit: true })
            ];
        }
        if (node.nodeType === 'KPI') {
            return [
                item('Modify KPI', 'edit', 'modify', { requireEdit: true }),
                item('Clone KPI', 'copy', 'clone', { requireEdit: true }),
                item('Configure Measurement', 'clock', 'configure-measurement', { sep: true, requireEdit: true }),
                item('Configure Annual Target', 'chart', 'configure-annual-target', { requireEdit: true }),
                item('Configure Quarterly Targets', 'event', 'configure-quarterly-targets', { requireEdit: true }),
                item('Assign KPI Owner', 'user', 'assign-owner', { sep: true, requireEdit: true }),
                item('Configure Weight', 'equal', 'configure-weight', { requireEdit: true }),
                item('Configure Data Source', 'link', 'configure-measurement', { requireEdit: true }),
                item('Configure Scoring Formula', 'formula', 'configure-formula', { sep: true, requireEdit: true }),
                item('Configure Evidence Requirements', 'doc', 'configure-evidence', { requireEdit: true }),
                item('View KPI Details', 'info', 'view-details', { sep: true }),
                item('Delete KPI', 'trash', 'delete', { sep: true, requireEdit: true })
            ];
        }
        return [
            item('View Initiative Details', 'info', 'view-details'),
            item('Modify Initiative', 'edit', 'modify', { requireEdit: true })
        ];
    }

    function renderDetailsPanel() {
        var node = state.selectedNode;
        $('#detailPanelHeading').text(node ? (node.code + ' · ' + node.name) : 'Select a node');
        $('#detailNodeBadge').html(node ? formatTypeTag(node.nodeType) : '');

        var tabsDef = [
            { title: 'General', icon: 'info', render: function ($el) { renderGeneralTab($el, node); } },
            { title: 'Objectives', icon: 'hierarchy', render: function ($el) { renderObjectivesTab($el, node); } },
            { title: 'KPIs', icon: 'bulletedlist', render: function ($el) { renderKpisTab($el, node); } },
            { title: 'Settings', icon: 'preferences', render: function ($el) { renderSettingsTab($el, node); } }
        ];

        if (!tabsInstance) {
            tabsInstance = epms.tabs('#planDetailTabs', tabsDef, {
                selectedIndex: state.activeTabIndex,
                onSelectionChanged: function (e) {
                    state.activeTabIndex = e.component.option('selectedIndex') || 0;
                }
            });
        } else {
            tabsInstance.option('dataSource', tabsDef.map(function (t) { return { title: t.title, icon: t.icon }; }));
            tabsInstance.option('itemTemplate', function (itemData, idx, el) { tabsDef[idx].render($(el)); });
            tabsInstance.repaint();
        }
    }

    function renderGeneralTab($el, node) {
        $el.empty().css('padding', '14px 4px 4px');
        if (!node) {
            $('<div class="epms-empty">').text('Select any Strategic Plan, Perspective, Objective, or KPI in the hierarchy to inspect and configure its properties.').appendTo($el);
            return;
        }
        var editable = state.canEdit && !isPlanLockedForDirectEdit();
        var m = node.meta || {};
        var formData = {
            code: node.code,
            name: node.name,
            description: node.description || '',
            startDate: node.startDate ? new Date(node.startDate) : null,
            endDate: node.endDate ? new Date(node.endDate) : null,
            startYear: m.startYear || (node.startDate ? new Date(node.startDate).getFullYear() : new Date().getFullYear()),
            endYear: m.endYear || (node.endDate ? new Date(node.endDate).getFullYear() : new Date().getFullYear()),
            status: node.status,
            weightPct: Number(node.weightPct || 0),
            ownerUnitId: node.ownerUnitId || (state.units[0] && state.units[0].id),
            ownerEmployeeId: node.ownerEmployeeId || null
        };

        var formItems = [
            { dataField: 'code', label: { text: 'Code' }, isRequired: true, editorOptions: { readOnly: !editable || node.nodeType === 'INITIATIVE' } },
            { dataField: 'name', label: { text: 'Name' }, isRequired: true, editorOptions: { readOnly: !editable } },
            { dataField: 'status', label: { text: 'Status' }, editorType: 'dxSelectBox', editorOptions: { items: ['DRAFT', 'SUBMITTED', 'APPROVED', 'ACTIVE', 'CLOSED'], readOnly: true } },
            { dataField: 'weightPct', label: { text: 'Weight (%)' }, editorType: 'dxNumberBox', editorOptions: { min: 0, max: 100, format: '#0.##', readOnly: !editable || node.nodeType === 'PLAN' } },
            { dataField: 'ownerUnitId', label: { text: 'Owner Unit' }, editorType: 'dxSelectBox', editorOptions: { items: state.units, valueExpr: 'id', displayExpr: 'label', searchEnabled: true, readOnly: !editable || node.nodeType === 'PERSPECTIVE' } },
            { dataField: 'ownerEmployeeId', label: { text: 'Responsible Owner' }, editorType: 'dxSelectBox', editorOptions: { items: state.employees, valueExpr: 'id', displayExpr: 'label', searchEnabled: true, showClearButton: true, readOnly: !editable || node.nodeType === 'PLAN' || node.nodeType === 'PERSPECTIVE' } },
            { dataField: 'startDate', label: { text: 'Start Date' }, editorType: 'dxDateBox', editorOptions: { displayFormat: 'yyyy-MM-dd', readOnly: !editable || (node.nodeType !== 'PLAN' && node.nodeType !== 'KPI' && node.nodeType !== 'INITIATIVE') } },
            { dataField: 'endDate', label: { text: 'End Date' }, editorType: 'dxDateBox', editorOptions: { displayFormat: 'yyyy-MM-dd', readOnly: !editable || (node.nodeType !== 'PLAN' && node.nodeType !== 'KPI' && node.nodeType !== 'INITIATIVE') } }
        ];
        if (node.nodeType === 'PLAN') {
            formItems.push(
                { dataField: 'startYear', label: { text: 'Start Year' }, editorType: 'dxNumberBox', editorOptions: { readOnly: true } },
                { dataField: 'endYear', label: { text: 'End Year' }, editorType: 'dxNumberBox', editorOptions: { readOnly: true } }
            );
        }
        formItems.push({ dataField: 'description', label: { text: 'Description' }, colSpan: 2, editorType: 'dxTextArea', editorOptions: { height: 78, readOnly: !editable } });

        var formWrap = $('<div>').appendTo($el);
        generalFormInstance = formWrap.dxForm({
            formData: formData,
            colCountByScreen: { xs: 1, md: 2, lg: 2 },
            items: formItems,
            onFieldDataChanged: function () { setDirty(true); }
        }).dxForm('instance');

        var actions = $('<div class="epms-form-actions">').appendTo($el);
        if (editable) {
            $('<div>').appendTo(actions).dxButton({
                text: 'Save Changes', icon: 'save', type: 'success',
                onClick: function () { saveActiveDetailsForm(); }
            });
        }
        $('<div>').appendTo(actions).dxButton({
            text: 'Clone Element', icon: 'copy',
            disabled: !state.canEdit,
            onClick: function () { execCommand('clone', node); }
        });
    }

    function saveActiveDetailsForm() {
        if (!generalFormInstance || !state.selectedNode) return;
        var res = generalFormInstance.validate();
        if (!res.isValid) { epms.toast('Please complete required fields.', 'warning'); return; }
        var d = generalFormInstance.option('formData');
        var node = state.selectedNode;

        if (d.startDate && d.endDate && new Date(d.endDate) < new Date(d.startDate)) {
            epms.toast('End date cannot be earlier than Start date.', 'error');
            return;
        }

        confirmLockedMutationIfNeeded(function (confirmed) {
            var reqPromise = null;
            var undoReq = null;
            if (node.nodeType === 'PLAN') {
                var m = node.meta || {};
                var payload = {
                    fiscalYearLabel: d.name,
                    planCode: d.code,
                    planType: m.planType || 'STRATEGIC_PLAN',
                    calendarType: m.calendarType || 'GC',
                    ownerUnitId: d.ownerUnitId || null,
                    description: d.description,
                    startDateUtc: d.startDate ? new Date(d.startDate).toISOString() : new Date().toISOString(),
                    endDateUtc: d.endDate ? new Date(d.endDate).toISOString() : new Date().toISOString(),
                    capPolicyDefaultPct: m.capPolicyDefaultPct || 120,
                    weightTolerancePct: m.weightTolerancePct || 0.01,
                    finalizationCompletenessGatePct: m.finalizationCompletenessGatePct || 100,
                    pipTriggerThresholdPct: m.pipTriggerThresholdPct || 70,
                    advisoryWarningThresholdPct: m.advisoryWarningThresholdPct || 80
                };
                var prevPayload = Object.assign({}, payload, { fiscalYearLabel: node.name, planCode: node.code, description: node.description, ownerUnitId: node.ownerUnitId });
                reqPromise = function () { return epms.putJson('/api/v1/cycles/' + node.entityId, payload); };
                undoReq = function () { return epms.putJson('/api/v1/cycles/' + node.entityId, prevPayload); };
            } else if (node.nodeType === 'PERSPECTIVE') {
                var pPayload = { cycleId: state.cycleId, perspectiveCode: d.code, nameEn: d.name, nameAm: d.description, weightPct: Number(d.weightPct || 0), displayOrder: node.displayOrder || 1, isActive: node.status !== 'INACTIVE' };
                var pPrev = { cycleId: state.cycleId, perspectiveCode: node.code, nameEn: node.name, nameAm: node.description, weightPct: Number(node.weightPct || 0), displayOrder: node.displayOrder || 1, isActive: node.status !== 'INACTIVE' };
                reqPromise = function () { return epms.putJson('/api/v1/perspectives/' + node.entityId, pPayload); };
                undoReq = function () { return epms.putJson('/api/v1/perspectives/' + node.entityId, pPrev); };
            } else if (node.nodeType === 'OBJECTIVE') {
                var om = node.meta || {};
                var oPayload = { cycleId: state.cycleId, perspectiveId: om.perspectiveId, ownerUnitId: d.ownerUnitId, ownerEmployeeId: d.ownerEmployeeId || null, objectiveCode: d.code, titleEn: d.name, description: d.description, weightPct: Number(d.weightPct || 0), themeId: om.themeId || null };
                var oPrev = { cycleId: state.cycleId, perspectiveId: om.perspectiveId, ownerUnitId: node.ownerUnitId, ownerEmployeeId: node.ownerEmployeeId || null, objectiveCode: node.code, titleEn: node.name, description: node.description, weightPct: Number(node.weightPct || 0), themeId: om.themeId || null };
                reqPromise = function () { return epms.putJson('/api/v1/objectives/' + node.entityId, oPayload); };
                undoReq = function () { return epms.putJson('/api/v1/objectives/' + node.entityId, oPrev); };
            } else if (node.nodeType === 'KPI') {
                var km = node.meta || {};
                var kPayload = {
                    objectiveId: km.objectiveId, kpiCode: d.code, nameEn: d.name, description: d.description,
                    kpiType: km.kpiType || 'HIGHER_IS_BETTER', accumulationMethod: km.accumulationMethod || 'POINT_IN_TIME',
                    unitOfMeasure: km.unitOfMeasure || '%', baselineValue: km.baselineValue, annualTargetValue: km.annualTargetValue,
                    isBaselineRelative: !!km.isBaselineRelative, weightPct: Number(d.weightPct || 10),
                    floorPct: km.floorPct != null ? km.floorPct : 0, capPct: km.capPct != null ? km.capPct : 120,
                    toleranceInner: km.toleranceInner, toleranceOuter: km.toleranceOuter, zeroTargetPenaltyScale: km.zeroTargetPenaltyScale,
                    evidenceRequired: km.evidenceRequired || 'OPTIONAL', minVerificationLevel: km.minVerificationLevel || 'MANAGER',
                    measurementFrequency: km.measurementFrequency || null,
                    targetStartDateUtc: d.startDate ? new Date(d.startDate).toISOString() : null,
                    targetCompletionDateUtc: d.endDate ? new Date(d.endDate).toISOString() : null,
                    category: km.category, isLeadingIndicator: !!km.isLeadingIndicator,
                    ownerUnitId: d.ownerUnitId || null, ownerEmployeeId: d.ownerEmployeeId || null
                };
                var kPrev = Object.assign({}, kPayload, { kpiCode: node.code, nameEn: node.name, description: node.description, weightPct: Number(node.weightPct || 10), ownerUnitId: node.ownerUnitId, ownerEmployeeId: node.ownerEmployeeId });
                reqPromise = function () { return epms.putJson('/api/v1/kpis/' + node.entityId, kPayload); };
                undoReq = function () { return epms.putJson('/api/v1/kpis/' + node.entityId, kPrev); };
            } else if (node.nodeType === 'INITIATIVE') {
                var im = node.meta || {};
                var iPayload = {
                    cycleId: state.cycleId, initiativeCode: d.code, nameEn: d.name, description: d.description,
                    ownerUnitId: d.ownerUnitId, ownerEmployeeId: d.ownerEmployeeId || null, priority: im.priority || 'NORMAL',
                    startDateUtc: d.startDate ? new Date(d.startDate).toISOString() : null,
                    endDateUtc: d.endDate ? new Date(d.endDate).toISOString() : null,
                    budgetAmount: im.budgetAmount || 0
                };
                reqPromise = function () { return epms.putJson('/api/v1/initiatives/' + node.entityId, iPayload); };
            }

            if (!reqPromise) return;
            reqPromise().done(function () {
                if (undoReq) {
                    pushUndo({ label: 'Update ' + node.code, undo: undoReq, redo: reqPromise });
                }
                epms.toast('Saved changes to ' + node.code + '.');
                loadDesignerTree(state.cycleId);
            }).fail(function (xhr) {
                epms.toast(epms.apiError(xhr, 'Failed to save changes.'), 'error');
            });
        });
    }

    function renderObjectivesTab($el, node) {
        $el.empty().css('padding', '14px 4px 4px');
        var objectives = state.nodes.filter(function (n) { return n.nodeType === 'OBJECTIVE'; });
        if (node && node.nodeType === 'PERSPECTIVE') {
            objectives = objectives.filter(function (o) { return o.parentId === node.nodeId; });
        } else if (node && node.nodeType === 'OBJECTIVE') {
            objectives = [node];
        } else if (node && node.nodeType === 'KPI') {
            var parentObj = findNodeById(node.parentId);
            objectives = parentObj ? [parentObj] : [];
        }

        var tb = $('<div class="epms-toolbar">').appendTo($el);
        if (state.canEdit && !isPlanLockedForDirectEdit()) {
            $('<div>').appendTo(tb).dxButton({
                text: 'Add Objective', icon: 'add', type: 'success',
                onClick: function () { execCommand('add-objective', node); }
            });
            if (node && node.nodeType === 'PERSPECTIVE') {
                $('<div>').appendTo(tb).dxButton({
                    text: 'Auto-Rebalance Objective Weights', icon: 'equal',
                    onClick: function () { rebalanceLevel('OBJECTIVE', node.entityId); }
                });
            }
        }

        var sum = objectives.reduce(function (acc, o) { return acc + Number(o.weightPct || 0); }, 0);
        $('<div class="epms-callout" style="margin-bottom:10px">')
            .text('Showing ' + objectives.length + ' Strategic Objective(s) · Combined Weight: ' + sum.toFixed(1) + '%')
            .appendTo($el);

        $('<div>').appendTo($el).dxDataGrid({
            dataSource: objectives,
            keyExpr: 'nodeId',
            showBorders: true,
            rowAlternationEnabled: true,
            paging: { pageSize: 8 },
            onRowClick: function (e) { if (e.data) selectNodeById(e.data.nodeId); },
            columns: [
                { dataField: 'code', caption: 'Code', width: 105 },
                { dataField: 'name', caption: 'Objective' },
                { dataField: 'weightPct', caption: 'Weight %', width: 88, alignment: 'right' },
                { dataField: 'ownerName', caption: 'Owner', width: 135 },
                { dataField: 'status', caption: 'Status', width: 100, cellTemplate: function (c, i) { c.html(epms.statusBadge(i.value)); } }
            ]
        });
    }

    function renderKpisTab($el, node) {
        $el.empty().css('padding', '14px 4px 4px');
        if (node && node.nodeType === 'KPI') {
            var m = node.meta || {};
            var tb = $('<div class="epms-toolbar">').appendTo($el);
            if (state.canEdit && !isPlanLockedForDirectEdit()) {
                $('<div>').appendTo(tb).dxButton({ text: 'Annual & Quarterly Targets', icon: 'event', type: 'success', onClick: function () { execCommand('configure-quarterly-targets', node); } });
                $('<div>').appendTo(tb).dxButton({ text: 'Scoring Formula', icon: 'formula', onClick: function () { execCommand('configure-formula', node); } });
                $('<div>').appendTo(tb).dxButton({ text: 'Evidence Policy', icon: 'doc', onClick: function () { execCommand('configure-evidence', node); } });
            }
            $('<div class="epms-detail-list">').append(
                detailRow('KPI Type & Polarity', m.kpiType),
                detailRow('Accumulation Rule', m.accumulationMethod),
                detailRow('Baseline -> Annual Target', (m.baselineValue != null ? m.baselineValue : '—') + ' -> ' + (m.annualTargetValue != null ? m.annualTargetValue : '—') + ' ' + (m.unitOfMeasure || '')),
                detailRow('Floor / Cap (%)', (m.floorPct != null ? m.floorPct : 0) + '% / ' + (m.capPct != null ? m.capPct : 120) + '%'),
                detailRow('Measurement Frequency', m.measurementFrequency || 'Derived from Accumulation'),
                detailRow('Evidence Policy', (m.evidenceRequired || 'OPTIONAL') + ' (' + (m.minVerificationLevel || 'SELF') + ')')
            ).appendTo($el);
            return;
        }

        var kpis = state.nodes.filter(function (n) { return n.nodeType === 'KPI'; });
        if (node && node.nodeType === 'OBJECTIVE') {
            kpis = kpis.filter(function (k) { return k.parentId === node.nodeId; });
        } else if (node && node.nodeType === 'PERSPECTIVE') {
            var objIds = state.nodes.filter(function (o) { return o.nodeType === 'OBJECTIVE' && o.parentId === node.nodeId; }).map(function (o) { return o.nodeId; });
            kpis = kpis.filter(function (k) { return objIds.indexOf(k.parentId) >= 0; });
        }

        var tb2 = $('<div class="epms-toolbar">').appendTo($el);
        if (state.canEdit && !isPlanLockedForDirectEdit()) {
            $('<div>').appendTo(tb2).dxButton({ text: 'Add KPI', icon: 'add', type: 'success', onClick: function () { execCommand('add-kpi', node); } });
            if (node && node.nodeType === 'OBJECTIVE') {
                $('<div>').appendTo(tb2).dxButton({ text: 'Auto-Rebalance KPI Weights', icon: 'equal', onClick: function () { rebalanceLevel('KPI', node.entityId); } });
            }
        }
        $('<div>').appendTo($el).dxDataGrid({
            dataSource: kpis,
            keyExpr: 'nodeId',
            showBorders: true,
            rowAlternationEnabled: true,
            paging: { pageSize: 8 },
            onRowClick: function (e) { if (e.data) selectNodeById(e.data.nodeId); },
            columns: [
                { dataField: 'code', caption: 'Code', width: 105 },
                { dataField: 'name', caption: 'KPI' },
                { dataField: 'weightPct', caption: 'Wt %', width: 70, alignment: 'right' },
                { caption: 'Target', width: 95, calculateCellValue: function (r) { return (r.meta && r.meta.annualTargetValue != null) ? (r.meta.annualTargetValue + ' ' + (r.meta.unitOfMeasure || '')) : '—'; } },
                { dataField: 'status', caption: 'Status', width: 90, cellTemplate: function (c, i) { c.html(epms.statusBadge(i.value)); } }
            ]
        });
    }

    function detailRow(lbl, val) {
        return $('<div class="epms-detail-row">')
            .append($('<div class="epms-detail-lbl">').text(lbl))
            .append($('<div class="epms-detail-val">').text(val == null ? '—' : String(val)));
    }

    function renderSettingsTab($el, node) {
        $el.empty().css('padding', '14px 4px 4px');
        var wv = state.weightValidation || { valid: true, issues: [], tolerancePct: 0.01 };
        var box = $('<div class="epms-callout ' + (wv.valid ? '' : 'amber') + '">').appendTo($el);
        box.append($('<b>').text(wv.valid ? 'Weight Validation Passed ' : 'Weight Validation Warnings '));
        box.append($('<span>').text('· Tolerance ±' + Number(wv.tolerancePct || 0.01) + '%'));
        if (wv.issues && wv.issues.length) {
            var ul = $('<ul style="margin:6px 0 0 18px;padding:0">').appendTo(box);
            wv.issues.forEach(function (iss) { $('<li>').text(iss).appendTo(ul); });
        }

        if (state.canEdit && !isPlanLockedForDirectEdit()) {
            var tb = $('<div class="epms-toolbar">').appendTo($el);
            $('<div>').appendTo(tb).dxButton({ text: 'Rebalance Perspectives to 100%', icon: 'equal', onClick: function () { rebalanceLevel('PERSPECTIVE', null); } });
            if (node && (node.nodeType === 'PERSPECTIVE' || node.nodeType === 'OBJECTIVE')) {
                $('<div>').appendTo(tb).dxButton({
                    text: 'Rebalance Children to 100%', icon: 'equal',
                    onClick: function () { rebalanceLevel(node.nodeType === 'PERSPECTIVE' ? 'OBJECTIVE' : 'KPI', node.entityId); }
                });
            }
        }

        $('<h4 style="margin:12px 0 6px;font-size:13px">Change History (Audit Ledger)</h4>').appendTo($el);
        var histBox = $('<div>').appendTo($el);
        if (!node) {
            histBox.text('Select a node to load its audit trail.');
            return;
        }
        $.getJSON('/api/v1/plan-designer/history/' + encodeURIComponent(node.entityId)).done(function (logs) {
            histBox.dxDataGrid({
                dataSource: logs || [],
                showBorders: true,
                paging: { pageSize: 5 },
                columns: [
                    { dataField: 'eventType', caption: 'Event', width: 150 },
                    { dataField: 'actorUserId', caption: 'Actor', width: 130 },
                    { dataField: 'afterPayloadJson', caption: 'Detail' },
                    { dataField: 'createdAtUtc', caption: 'Timestamp', dataType: 'datetime', width: 150 }
                ]
            });
        });
    }

    function renderGantt() {
        var host = $('#planGantt').empty();
        if (!state.ganttVisible) return;

        $('#ganttScaleSelect').dxSelectBox({
            items: [
                { id: 'year', text: 'Year View' },
                { id: 'quarter', text: 'Quarter View' },
                { id: 'month', text: 'Month View' },
                { id: 'day', text: 'Day View' }
            ],
            valueExpr: 'id', displayExpr: 'text', value: state.ganttScale, width: 145,
            onValueChanged: function (e) { state.ganttScale = e.value; renderGantt(); }
        });
        $('#btnGanttToday').dxButton({
            text: 'Sync Selection', icon: 'find',
            onClick: function () { if (state.selectedNode) syncGanttSelection(state.selectedNode.nodeId); }
        });
        $('#btnGanttCollapse').dxButton({
            text: 'Expand Timeline', icon: 'chevrondown',
            onClick: function () { ganttCollapsedKeys = {}; renderGantt(); }
        });

        // Native DevExtreme dxGantt when devexpress-gantt module is loaded; synced HTML5 timeline fallback otherwise
        var allowedIds = {};
        getFilteredNodes().forEach(function (n) { allowedIds[n.nodeId] = true; });
        var filteredTasks = (state.ganttTasks || []).filter(function (t) { return !!allowedIds[t.id]; });
        if (typeof $.fn.dxGantt === 'function') {
            var scaleMap = { year: 'years', quarter: 'quarters', month: 'months', day: 'days' };
            ganttInstance = $('<div>').appendTo(host).dxGantt({
                tasks: { dataSource: filteredTasks },
                scaleType: scaleMap[state.ganttScale] || 'quarters',
                height: 360,
                taskListWidth: 420,
                editing: { enabled: state.canEdit && !isPlanLockedForDirectEdit(), allowTaskUpdating: true, allowTaskDeleting: false, allowTaskAdding: false },
                columns: [
                    { dataField: 'title', caption: 'Strategic Element', width: 220 },
                    { dataField: 'start', caption: 'Start Date', dataType: 'date', width: 95 },
                    { dataField: 'end', caption: 'End Date', dataType: 'date', width: 95 }
                ],
                onSelectionChanged: function (e) {
                    if (e.selectedRowKey) selectNodeById(e.selectedRowKey);
                },
                onTaskUpdated: function (e) {
                    var task = state.ganttTasks.find(function (t) { return t.id === e.key; });
                    if (!task) return;
                    persistDatesUpdate(task.nodeType, task.entityId, e.values.start || task.start, e.values.end || task.end);
                }
            }).dxGantt('instance');
            return;
        }

        // Synchronized Hierarchical Gantt Table + Interactive Timeline Bars
        var minMs = Infinity, maxMs = -Infinity;
        state.nodes.forEach(function (n) {
            if (n.startDate) minMs = Math.min(minMs, new Date(n.startDate).getTime());
            if (n.endDate) maxMs = Math.max(maxMs, new Date(n.endDate).getTime());
        });
        if (!isFinite(minMs) || !isFinite(maxMs) || maxMs <= minMs) {
            minMs = Date.UTC(new Date().getUTCFullYear(), 0, 1);
            maxMs = Date.UTC(new Date().getUTCFullYear(), 11, 31);
        }
        var totalSpan = Math.max(86400000, maxMs - minMs);

        var wrap = $('<div class="epms-gantt-wrap"><div class="epms-gantt-scroller"></div></div>').appendTo(host);
        var scroller = wrap.find('.epms-gantt-scroller');
        var table = $('<table class="epms-gantt-table">').appendTo(scroller);
        var thead = $('<thead><tr></tr></thead>').appendTo(table).find('tr');
        thead.append('<th>Strategic Element</th><th style="width:104px">Start Date</th><th style="width:104px">End Date</th><th style="width:76px;text-align:right">Duration</th><th>Timeline (' + epms.esc(state.ganttScale.toUpperCase()) + ')</th>');

        var tbody = $('<tbody>').appendTo(table);
        var depthOf = { PLAN: 0, PERSPECTIVE: 1, OBJECTIVE: 2, KPI: 3, INITIATIVE: 3 };

        function isAncestorCollapsed(node) {
            var p = findNodeById(node.parentId);
            while (p) {
                if (ganttCollapsedKeys[p.nodeId]) return true;
                p = findNodeById(p.parentId);
            }
            return false;
        }

        state.nodes.forEach(function (n) {
            if (isAncestorCollapsed(n)) return;
            var hasChildren = state.nodes.some(function (c) { return c.parentId === n.nodeId; });
            var sTime = n.startDate ? new Date(n.startDate).getTime() : minMs;
            var eTime = n.endDate ? new Date(n.endDate).getTime() : maxMs;
            var invalid = eTime < sTime;
            var days = Math.max(0, Math.round((eTime - sTime) / 86400000) + 1);
            var leftPct = Math.max(0, Math.min(98, ((sTime - minMs) / totalSpan) * 100));
            var widthPct = invalid ? 6 : Math.max(2, Math.min(100 - leftPct, ((Math.max(eTime, sTime) - sTime) / totalSpan) * 100));

            var tr = $('<tr class="epms-gantt-row">')
                .attr('data-node-id', n.nodeId)
                .toggleClass('is-selected', state.selectedNode && state.selectedNode.nodeId === n.nodeId)
                .toggleClass('is-invalid-dates', invalid)
                .on('click', function () { selectNodeById(n.nodeId); });

            var nameTd = $('<td>').css('padding-left', (10 + (depthOf[n.nodeType] || 0) * 18) + 'px');
            if (hasChildren) {
                $('<button type="button" class="dx-button" style="border:none;background:transparent;padding:0 5px;cursor:pointer">')
                    .text(ganttCollapsedKeys[n.nodeId] ? '+' : '−')
                    .on('click', function (ev) {
                        ev.stopPropagation();
                        ganttCollapsedKeys[n.nodeId] = !ganttCollapsedKeys[n.nodeId];
                        renderGantt();
                    })
                    .appendTo(nameTd);
            }
            $('<span style="font-weight:600">').text(n.code + ' · ' + n.name).appendTo(nameTd);
            tr.append(nameTd);
            tr.append($('<td class="epms-tabular">').text(n.startDate || '—'));
            tr.append($('<td class="epms-tabular">').text(n.endDate || '—'));
            tr.append($('<td class="epms-tabular" style="text-align:right">').text(invalid ? 'Invalid!' : (days + 'd')));

            var barTd = $('<td>');
            var track = $('<div class="epms-gantt-track">').appendTo(barTd);
            var barCls = invalid ? 'invalid' : String(n.nodeType || 'kpi').toLowerCase();
            $('<div class="epms-gantt-bar ' + barCls + '">')
                .css({ left: leftPct + '%', width: widthPct + '%' })
                .attr('title', n.name + ' (' + (n.startDate || '?') + ' -> ' + (n.endDate || '?') + ')')
                .text(n.code)
                .on('dblclick', function (ev) {
                    ev.stopPropagation();
                    if (state.canEdit && (n.nodeType === 'PLAN' || n.nodeType === 'KPI' || n.nodeType === 'INITIATIVE')) {
                        openEditDatesModal(n);
                    }
                })
                .appendTo(track);
            tr.append(barTd);
            tbody.append(tr);
        });
    }

    function syncGanttSelection(nodeId) {
        if (!nodeId) return;
        $('#planGantt .epms-gantt-row').removeClass('is-selected');
        var row = $('#planGantt .epms-gantt-row[data-node-id="' + nodeId.replace(/"/g, '\\"') + '"]');
        if (row.length) row.addClass('is-selected');
    }

    function selectNodeById(nodeId) {
        var node = findNodeById(nodeId);
        if (!node) return;
        state.selectedNode = node;
        if (treeInstance) treeInstance.selectRows([nodeId], false);
        syncGanttSelection(nodeId);
        renderStatusBar();
        updateToolbarStates();
        renderDetailsPanel();
    }

    function rebalanceLevel(level, parentEntityId) {
        confirmLockedMutationIfNeeded(function (confirmed) {
            epms.postJson('/api/v1/plan-designer/weights/rebalance', {
                cycleId: state.cycleId,
                level: level,
                parentEntityId: parentEntityId,
                confirmLockedPlanEdit: confirmed
            }).done(function () {
                epms.toast('Weights balanced cleanly to 100%.');
                loadDesignerTree(state.cycleId);
            }).fail(function (xhr) {
                epms.toast(epms.apiError(xhr, 'Weight rebalance failed.'), 'error');
            });
        });
    }

    function persistDatesUpdate(nodeType, entityId, startVal, endVal) {
        var s = new Date(startVal), e = new Date(endVal);
        if (e < s) { epms.toast('Invalid date range: End Date must be after Start Date.', 'error'); return; }
        confirmLockedMutationIfNeeded(function (confirmed) {
            epms.putJson('/api/v1/plan-designer/nodes/' + encodeURIComponent(nodeType) + '/' + encodeURIComponent(entityId) + '/dates', {
                cycleId: state.cycleId,
                startDateUtc: s.toISOString(),
                endDateUtc: e.toISOString(),
                confirmLockedPlanEdit: confirmed
            }).done(function () {
                epms.toast('Timeline dates updated.');
                loadDesignerTree(state.cycleId);
            }).fail(function (xhr) {
                epms.toast(epms.apiError(xhr, 'Could not update dates.'), 'error');
            });
        });
    }

    function openEditDatesModal(node) {
        epms.openCrud({
            title: 'Schedule Window — ' + node.code,
            url: '/api/v1/plan-designer/nodes/' + encodeURIComponent(node.nodeType) + '/' + encodeURIComponent(node.entityId) + '/dates',
            method: 'PUT',
            data: { cycleId: state.cycleId, startDateUtc: node.startDate, endDateUtc: node.endDate, confirmLockedPlanEdit: true },
            fields: [
                { name: 'startDateUtc', label: 'Start Date', type: 'date', required: true },
                { name: 'endDateUtc', label: 'End Date', type: 'date', required: true }
            ],
            validate: function (d) {
                if (new Date(d.endDateUtc) < new Date(d.startDateUtc)) return 'End Date must be on or after Start Date.';
                return null;
            },
            transform: function (d) {
                return {
                    cycleId: state.cycleId,
                    startDateUtc: new Date(d.startDateUtc).toISOString(),
                    endDateUtc: new Date(d.endDateUtc).toISOString(),
                    confirmLockedPlanEdit: true,
                    rowVersionBase64: node.rowVersionBase64
                };
            },
            onSaved: function () { loadDesignerTree(state.cycleId); }
        });
    }

    function openSaveAsModal() {
        var activePlan = state.plans.find(function (p) { return p.id === state.cycleId; });
        if (!activePlan) return;
        epms.openCrud({
            title: 'Save Strategic Plan As New Version',
            url: '/api/v1/plan-designer/save-as',
            data: { sourceCycleId: state.cycleId, newPlanLabel: activePlan.label + ' v2', newPlanCode: activePlan.code + '-V2', planType: activePlan.planType },
            fields: [
                { name: 'newPlanLabel', label: 'New Plan Name', required: true },
                { name: 'newPlanCode', label: 'New Plan Code', required: true },
                { name: 'planType', label: 'Plan Type', type: 'select', items: ['STRATEGIC_PLAN', 'ANNUAL_PLAN', 'SUBORDINATE_CHILD', 'DEPARTMENT_PLAN'].map(function (x) { return { id: x, text: x }; }) },
                { name: 'description', label: 'Description', type: 'textarea', colSpan: 2 }
            ],
            onSaved: function (resp) {
                if (resp && resp.targetCycleId) loadDesignerTree(resp.targetCycleId);
                else loadDesignerTree(state.cycleId);
            }
        });
    }

    function exportPlan(kind) {
        if (kind === 'pdf') { window.print(); return; }
        if (kind === 'json') {
            var blob = new Blob([JSON.stringify({ cycleId: state.cycleId, nodes: state.nodes, weightValidation: state.weightValidation }, null, 2)], { type: 'application/json' });
            var a = document.createElement('a');
            a.href = URL.createObjectURL(blob);
            a.download = 'strategic-plan-blueprint.json';
            a.click();
            URL.revokeObjectURL(a.href);
            epms.toast('Exported plan blueprint JSON.');
            return;
        }
        var rows = state.nodes.map(function (n) {
            return { Code: n.code, Name: n.name, Type: n.nodeType, WeightPct: n.weightPct, Owner: n.ownerName, Status: n.status, StartDate: n.startDate, EndDate: n.endDate };
        });
        epms.exportRowsCsv(rows, 'strategic-plan-hierarchy.csv');
    }

    // Unified command dispatcher shared across Top Toolbar, Context Menu, and Details Tabs
    function execCommand(action, node) {
        if (action === 'expand-all') {
            state.expandedKeys = state.nodes.map(function (n) { return n.nodeId; });
            if (treeInstance) treeInstance.option('expandedRowKeys', state.expandedKeys);
            return;
        }
        if (action === 'collapse-all') {
            state.expandedKeys = state.nodes.filter(function (n) { return n.nodeType === 'PLAN'; }).map(function (n) { return n.nodeId; });
            if (treeInstance) treeInstance.option('expandedRowKeys', state.expandedKeys);
            return;
        }
        if (action === 'view-details') {
            if (!node) return;
            epms.openDetail(node.code + ' — ' + node.name, [
                { label: 'Node Type', html: formatTypeTag(node.nodeType) },
                { label: 'Code', value: node.code },
                { label: 'Name', value: node.name },
                { label: 'Weight (%)', value: Number(node.weightPct || 0).toFixed(2) + '%' },
                { label: 'Owner', value: node.ownerName },
                { label: 'Status', html: epms.statusBadge(node.status) },
                { label: 'Start -> End', value: (node.startDate || '—') + ' -> ' + (node.endDate || '—') },
                { label: 'Description', value: node.description || '—' }
            ]);
            return;
        }
        if (action === 'open-settings') {
            state.activeTabIndex = 3;
            if (tabsInstance) tabsInstance.option('selectedIndex', 3);
            return;
        }
        if (action === 'open-kpis-tab') {
            state.activeTabIndex = 2;
            if (tabsInstance) tabsInstance.option('selectedIndex', 2);
            return;
        }
        if (action === 'modify') {
            state.activeTabIndex = 0;
            if (tabsInstance) tabsInstance.option('selectedIndex', 0);
            epms.toast('Editing ' + (node ? node.code : '') + ' in General details.');
            return;
        }
        if (action === 'move-up' || action === 'move-down') {
            if (!node) return;
            confirmLockedMutationIfNeeded(function (confirmed) {
                epms.postJson('/api/v1/plan-designer/nodes/reorder', {
                    cycleId: state.cycleId,
                    nodeType: node.nodeType,
                    entityId: node.entityId,
                    direction: action === 'move-up' ? 'UP' : 'DOWN',
                    confirmLockedPlanEdit: confirmed
                }).done(function () { loadDesignerTree(state.cycleId); })
                  .fail(function (xhr) { epms.toast(epms.apiError(xhr), 'error'); });
            });
            return;
        }
        if (action === 'clone') {
            if (!node) return;
            epms.openCrud({
                title: 'Clone ' + node.nodeType + ' — ' + node.code,
                url: '/api/v1/plan-designer/nodes/clone',
                data: { cycleId: state.cycleId, nodeType: node.nodeType, entityId: node.entityId, newCode: node.code + '-C', newName: node.name + ' (Copy)', confirmLockedPlanEdit: true },
                fields: [
                    { name: 'newCode', label: 'New Code', required: true },
                    { name: 'newName', label: 'New Name', required: true }
                ],
                onSaved: function (resp) {
                    if (node.nodeType === 'PLAN' && resp && resp.targetCycleId) loadDesignerTree(resp.targetCycleId);
                    else loadDesignerTree(state.cycleId);
                }
            });
            return;
        }
        if (action === 'delete') {
            if (!node) return;
            var delUrl = node.nodeType === 'PLAN' ? '/api/v1/cycles/' + node.entityId
                : node.nodeType === 'PERSPECTIVE' ? '/api/v1/perspectives/' + node.entityId
                : node.nodeType === 'OBJECTIVE' ? '/api/v1/objectives/' + node.entityId
                : node.nodeType === 'KPI' ? '/api/v1/kpis/' + node.entityId : null;
            if (!delUrl) { epms.toast('Delete from Initiatives module for portfolio items.', 'warning'); return; }
            epms.confirmAction('Delete ' + node.nodeType, 'Delete "' + node.code + ' — ' + node.name + '"? Child elements or actuals will block unsafe deletion.', function () {
                epms.deleteJson(delUrl).done(function () {
                    epms.toast('Deleted ' + node.code + '.');
                    if (node.nodeType === 'PLAN') state.cycleId = null;
                    state.selectedNode = null;
                    loadDesignerTree(state.cycleId);
                }).fail(function (xhr) { epms.toast(epms.apiError(xhr, 'Delete blocked.'), 'error'); });
            });
            return;
        }
        if (action === 'add-plan') {
            epms.openCrud({
                title: 'New Strategic Plan',
                url: '/api/v1/cycles',
                data: { calendarType: 'GC', planType: 'STRATEGIC_PLAN', startDateUtc: new Date(new Date().getFullYear(), 0, 1), endDateUtc: new Date(new Date().getFullYear() + 2, 11, 31), capPolicyDefaultPct: 120, weightTolerancePct: 0.01 },
                fields: [
                    { name: 'planCode', label: 'Plan Code', required: true },
                    { name: 'fiscalYearLabel', label: 'Plan Title / Label', required: true },
                    { name: 'planType', label: 'Plan Type', type: 'select', items: ['STRATEGIC_PLAN', 'ANNUAL_PLAN', 'SUBORDINATE_CHILD'].map(function (x) { return { id: x, text: x }; }) },
                    { name: 'ownerUnitId', label: 'Owner Unit', type: 'select', items: state.units.map(function (u) { return { id: u.id, text: u.label }; }) },
                    { name: 'startDateUtc', label: 'Start Date', type: 'date', required: true },
                    { name: 'endDateUtc', label: 'End Date', type: 'date', required: true },
                    { name: 'description', label: 'Description', type: 'textarea', colSpan: 2 }
                ],
                onSaved: function (resp) { loadDesignerTree(resp && resp.cycleId ? resp.cycleId : state.cycleId); }
            });
            return;
        }
        if (action === 'add-perspective') {
            epms.openCrud({
                title: 'Add Balanced Scorecard Perspective',
                url: '/api/v1/perspectives',
                data: { cycleId: state.cycleId, weightPct: 25, displayOrder: state.nodes.filter(function (n) { return n.nodeType === 'PERSPECTIVE'; }).length + 1, isActive: true },
                fields: [
                    { name: 'perspectiveCode', label: 'Code (e.g. FIN)', required: true },
                    { name: 'nameEn', label: 'Perspective Name', required: true },
                    { name: 'weightPct', label: 'Weight (%)', type: 'number', min: 0, max: 100, required: true },
                    { name: 'displayOrder', label: 'Order', type: 'number', min: 1, max: 20 }
                ],
                onSaved: function () { loadDesignerTree(state.cycleId); }
            });
            return;
        }
        if (action === 'add-objective') {
            var persps = state.nodes.filter(function (n) { return n.nodeType === 'PERSPECTIVE'; });
            var defaultPerspId = (node && node.nodeType === 'PERSPECTIVE') ? node.entityId : (persps[0] && persps[0].entityId);
            if (!defaultPerspId) { epms.toast('Create a Perspective before adding an Objective.', 'warning'); return; }
            var objDupTimer = null;
            epms.openCrud({
                title: 'Add Strategic Objective',
                intro: 'Duplicate codes or titles within the same Balanced Scorecard Perspective are blocked.',
                url: '/api/v1/objectives',
                data: { cycleId: state.cycleId, perspectiveId: defaultPerspId, ownerUnitId: state.units[0] && state.units[0].id, weightPct: 25 },
                fields: [
                    { name: 'perspectiveId', label: 'BSC Perspective', type: 'select', required: true, items: persps.map(function (p) { return { id: p.entityId, text: p.code + ' — ' + p.name }; }) },
                    { name: 'objectiveCode', label: 'Code', required: true },
                    { name: 'titleEn', label: 'Objective Title', required: true },
                    { name: 'weightPct', label: 'Weight (%)', type: 'number', min: 0, max: 100, required: true },
                    { name: 'ownerUnitId', label: 'Owner Unit', type: 'select', required: true, items: state.units.map(function (u) { return { id: u.id, text: u.label }; }) },
                    { name: 'ownerEmployeeId', label: 'Responsible Person', type: 'select', items: state.employees.map(function (e) { return { id: e.id, text: e.label }; }) },
                    { name: 'description', label: 'Description', type: 'textarea', colSpan: 2 }
                ],
                onFieldChanged: function (ev, form, fd, setWarning) {
                    if (ev.dataField !== 'perspectiveId' && ev.dataField !== 'objectiveCode' && ev.dataField !== 'titleEn') return;
                    clearTimeout(objDupTimer);
                    if (!fd.perspectiveId || (!fd.objectiveCode && !fd.titleEn)) { setWarning('', false); return; }
                    objDupTimer = setTimeout(function () {
                        $.getJSON('/api/v1/objectives/check-duplicate?cycleId=' + encodeURIComponent(state.cycleId)
                            + '&perspectiveId=' + encodeURIComponent(fd.perspectiveId)
                            + '&code=' + encodeURIComponent(fd.objectiveCode || '')
                            + '&title=' + encodeURIComponent(fd.titleEn || '')).done(function (res) {
                            if (res && res.duplicate && res.matches && res.matches.length) {
                                var m = res.matches[0];
                                setWarning('Duplicate prevented: "' + m.code + ' — ' + m.title + '" already exists in this perspective. Please reuse it.', true);
                            } else setWarning('', false);
                        });
                    }, 250);
                },
                onSaved: function () { loadDesignerTree(state.cycleId); }
            });
            return;
        }
        if (action === 'add-kpi') {
            var persps2 = state.nodes.filter(function (n) { return n.nodeType === 'PERSPECTIVE'; });
            var allObjs = state.nodes.filter(function (n) { return n.nodeType === 'OBJECTIVE'; });
            var defaultObj = (node && node.nodeType === 'OBJECTIVE') ? node : allObjs[0];
            if (!defaultObj) { epms.toast('Create a Strategic Objective before adding a KPI.', 'warning'); return; }
            var defPerspNode = defaultObj.parentId ? findNodeById(defaultObj.parentId) : null;
            var defPerspId = defPerspNode ? defPerspNode.entityId : (persps2[0] && persps2[0].entityId);
            function objsForPersp(pid) {
                return allObjs.filter(function (o) {
                    var pn = o.parentId ? findNodeById(o.parentId) : null;
                    return !pid || (pn && pn.entityId === pid);
                }).map(function (o) { return { id: o.entityId, text: o.code + ' — ' + o.name }; });
            }
            var kpiDupTimer = null;
            epms.openCrud({
                title: 'Add KPI',
                intro: 'Objectives are filtered by the selected Balanced Scorecard Perspective. Duplicate KPI codes or names in the same perspective are blocked.',
                url: '/api/v1/kpis',
                wide: true,
                data: {
                    perspectiveId: defPerspId,
                    objectiveId: defaultObj.entityId, kpiType: 'HIGHER_IS_BETTER', accumulationMethod: 'PERIOD_RATE',
                    unitOfMeasure: '%', baselineValue: 0, annualTargetValue: 100, weightPct: 25, floorPct: 0, capPct: 120,
                    evidenceRequired: 'OPTIONAL', minVerificationLevel: 'MANAGER', measurementFrequency: 'QUARTERLY',
                    ownerUnitId: state.units[0] && state.units[0].id
                },
                fields: [
                    { name: 'perspectiveId', label: 'BSC Perspective', type: 'select', required: true, items: persps2.map(function (p) { return { id: p.entityId, text: p.code + ' — ' + p.name }; }) },
                    { name: 'objectiveId', label: 'Strategic Objective (Filtered)', type: 'select', required: true, items: objsForPersp(defPerspId) },
                    { name: 'kpiCode', label: 'KPI Code', required: true },
                    { name: 'nameEn', label: 'KPI Name', required: true },
                    { name: 'kpiType', label: 'Scoring Type', type: 'select', required: true, items: ['HIGHER_IS_BETTER', 'LOWER_IS_BETTER', 'EXACT_TARGET', 'MILESTONE_BASED', 'BINARY_COMPLETION', 'QUALITATIVE_RUBRIC'].map(function (x) { return { id: x, text: x }; }) },
                    { name: 'accumulationMethod', label: 'Accumulation', type: 'select', required: true, items: ['CUMULATIVE_SUM', 'POINT_IN_TIME', 'WEIGHTED_AVERAGE', 'PERIOD_RATE'].map(function (x) { return { id: x, text: x }; }) },
                    { name: 'unitOfMeasure', label: 'Unit', required: true },
                    { name: 'annualTargetValue', label: 'Annual Target', type: 'number', required: true },
                    { name: 'weightPct', label: 'Weight (%)', type: 'number', min: 0.1, max: 100, required: true },
                    { name: 'ownerUnitId', label: 'Owner Unit', type: 'select', items: state.units.map(function (u) { return { id: u.id, text: u.label }; }) },
                    { name: 'ownerEmployeeId', label: 'KPI Owner', type: 'select', items: state.employees.map(function (e) { return { id: e.id, text: e.label }; }) }
                ],
                onFieldChanged: function (ev, form, fd, setWarning) {
                    if (ev.dataField === 'perspectiveId') {
                        var objEd = form.getEditor('objectiveId');
                        if (objEd) objEd.option({ items: objsForPersp(ev.value), value: null });
                        fd.objectiveId = null;
                    }
                    if (ev.dataField !== 'perspectiveId' && ev.dataField !== 'objectiveId' && ev.dataField !== 'kpiCode' && ev.dataField !== 'nameEn') return;
                    clearTimeout(kpiDupTimer);
                    if ((!fd.perspectiveId && !fd.objectiveId) || (!fd.kpiCode && !fd.nameEn)) { setWarning('', false); return; }
                    kpiDupTimer = setTimeout(function () {
                        $.getJSON('/api/v1/kpis/check-duplicate?perspectiveId=' + encodeURIComponent(fd.perspectiveId || '')
                            + '&objectiveId=' + encodeURIComponent(fd.objectiveId || '')
                            + '&code=' + encodeURIComponent(fd.kpiCode || '')
                            + '&name=' + encodeURIComponent(fd.nameEn || '')).done(function (res) {
                            if (res && res.duplicate && res.matches && res.matches.length) {
                                var m = res.matches[0];
                                setWarning('Duplicate prevented: "' + m.code + ' — ' + m.name + '" already exists in this perspective. Please reuse it.', true);
                            } else setWarning('', false);
                        });
                    }, 250);
                },
                onSaved: function () { loadDesignerTree(state.cycleId); }
            });
            return;
        }
        if (action === 'add-initiative') {
            var objs2 = state.nodes.filter(function (n) { return n.nodeType === 'OBJECTIVE'; });
            var defObjId = (node && node.nodeType === 'OBJECTIVE') ? node.entityId : (objs2[0] && objs2[0].entityId);
            if (!defObjId) { epms.toast('Select or create an Objective first.', 'warning'); return; }
            epms.openCrud({
                title: 'Add Strategic Initiative',
                url: '/api/v1/plan-designer/initiatives',
                data: { cycleId: state.cycleId, objectiveId: defObjId, priority: 'HIGH', contributionPct: 100, ownerUnitId: state.units[0] && state.units[0].id },
                fields: [
                    { name: 'objectiveId', label: 'Linked Objective', type: 'select', required: true, items: objs2.map(function (o) { return { id: o.entityId, text: o.code + ' — ' + o.name }; }) },
                    { name: 'initiativeCode', label: 'Initiative Code', required: true },
                    { name: 'nameEn', label: 'Initiative Name', required: true },
                    { name: 'priority', label: 'Priority', type: 'select', items: ['CRITICAL', 'HIGH', 'NORMAL', 'LOW'].map(function (x) { return { id: x, text: x }; }) },
                    { name: 'startDateUtc', label: 'Start Date', type: 'date' },
                    { name: 'endDateUtc', label: 'End Date', type: 'date' },
                    { name: 'description', label: 'Description', type: 'textarea', colSpan: 2 }
                ],
                onSaved: function () { loadDesignerTree(state.cycleId); }
            });
            return;
        }
        if (action === 'configure-weight') {
            if (!node) return;
            var newW = node.weightPct;
            epms.openCrud({
                title: 'Configure Weight — ' + node.code,
                url: '/api/v1/plan-designer/weights/rebalance',
                method: 'POST',
                data: { weightPct: Number(node.weightPct || 0) },
                fields: [{ name: 'weightPct', label: 'Weight (%)', type: 'number', min: 0, max: 100, required: true }],
                transform: function (d) {
                    newW = Number(d.weightPct);
                    var lvl = node.nodeType === 'PERSPECTIVE' ? 'PERSPECTIVE' : node.nodeType === 'OBJECTIVE' ? 'OBJECTIVE' : 'KPI';
                    var siblings = state.nodes.filter(function (s) { return s.nodeType === node.nodeType && s.parentId === node.parentId; });
                    var entries = siblings.map(function (s) { return { entityId: s.entityId, weightPct: s.entityId === node.entityId ? newW : Number(s.weightPct || 0) }; });
                    return { cycleId: state.cycleId, level: lvl, explicitWeights: entries, confirmLockedPlanEdit: true };
                },
                onSaved: function () { loadDesignerTree(state.cycleId); }
            });
            return;
        }
        if (action === 'assign-owner') {
            if (!node) return;
            state.activeTabIndex = 0;
            if (tabsInstance) tabsInstance.option('selectedIndex', 0);
            epms.toast('Update Owner Unit / Responsible Person in the General tab and click Save Changes.');
            return;
        }
        if (action === 'configure-measurement' && node && node.nodeType === 'KPI') {
            location.href = '/Planning/KpiDetail?kpiId=' + encodeURIComponent(node.entityId);
            return;
        }
        if (action === 'configure-formula' && node && node.nodeType === 'KPI') {
            var km = node.meta || {};
            epms.openCrud({
                title: 'Configure Scoring Formula — ' + node.code,
                url: '/api/v1/kpis/' + node.entityId + '/formula-versions',
                data: { direction: km.kpiType || 'HIGHER_IS_BETTER', accumulationMethod: km.accumulationMethod || 'PERIOD_RATE', floorPct: km.floorPct || 0, capPct: km.capPct || 120, expressionText: '(Actual / Target) * 100' },
                fields: [
                    { name: 'direction', label: 'Direction', type: 'select', required: true, items: ['HIGHER_IS_BETTER', 'LOWER_IS_BETTER', 'EXACT_TARGET', 'BINARY_COMPLETION'].map(function (x) { return { id: x, text: x }; }) },
                    { name: 'accumulationMethod', label: 'Accumulation', type: 'select', required: true, items: ['CUMULATIVE_SUM', 'PERIOD_RATE', 'POINT_IN_TIME', 'WEIGHTED_AVERAGE'].map(function (x) { return { id: x, text: x }; }) },
                    { name: 'floorPct', label: 'Floor (%)', type: 'number', min: 0, max: 100 },
                    { name: 'capPct', label: 'Cap (%)', type: 'number', min: 100, max: 300 },
                    { name: 'expressionText', label: 'Formula Expression', colSpan: 2 }
                ],
                onSaved: function () { loadDesignerTree(state.cycleId); }
            });
            return;
        }
        if ((action === 'configure-annual-target' || action === 'configure-evidence') && node && node.nodeType === 'KPI') {
            var km2 = node.meta || {};
            epms.openCrud({
                title: (action === 'configure-evidence' ? 'Evidence Policy' : 'Annual Target') + ' — ' + node.code,
                url: '/api/v1/kpis/' + node.entityId,
                method: 'PUT',
                data: {
                    objectiveId: km2.objectiveId, kpiCode: node.code, nameEn: node.name, description: node.description,
                    kpiType: km2.kpiType || 'HIGHER_IS_BETTER', accumulationMethod: km2.accumulationMethod || 'PERIOD_RATE',
                    unitOfMeasure: km2.unitOfMeasure || '%', baselineValue: km2.baselineValue, annualTargetValue: km2.annualTargetValue,
                    weightPct: Number(node.weightPct || 10), floorPct: km2.floorPct || 0, capPct: km2.capPct || 120,
                    evidenceRequired: km2.evidenceRequired || 'OPTIONAL', minVerificationLevel: km2.minVerificationLevel || 'MANAGER',
                    measurementFrequency: km2.measurementFrequency
                },
                fields: [
                    { name: 'baselineValue', label: 'Baseline Value', type: 'number' },
                    { name: 'annualTargetValue', label: 'Annual Target Value', type: 'number', required: true },
                    { name: 'evidenceRequired', label: 'Evidence Required', type: 'select', items: ['OPTIONAL', 'MANDATORY'].map(function (x) { return { id: x, text: x }; }) },
                    { name: 'minVerificationLevel', label: 'Min Verification Level', type: 'select', items: ['SELF', 'MANAGER', 'AUDITOR'].map(function (x) { return { id: x, text: x }; }) }
                ],
                onSaved: function () { loadDesignerTree(state.cycleId); }
            });
            return;
        }
        if (action === 'configure-quarterly-targets' && node && node.nodeType === 'KPI') {
            $.getJSON('/api/v1/plan-designer/kpis/' + node.entityId + '/targets?cycleId=' + encodeURIComponent(state.cycleId)).done(function (data) {
                var popup = $('<div>').appendTo(document.body);
                var periods = (data && data.periods) || [];
                popup.dxPopup({
                    title: 'Quarterly & Period Targets — ' + node.code,
                    width: 660, height: 'auto', showTitle: true, closeOnOutsideClick: false,
                    onHidden: function () { popup.remove(); },
                    contentTemplate: function (el) {
                        var grid = $('<div>').appendTo(el).dxDataGrid({
                            dataSource: periods,
                            keyExpr: 'periodId',
                            showBorders: true,
                            editing: { mode: 'cell', allowUpdating: true },
                            columns: [
                                { dataField: 'periodCode', caption: 'Period', width: 90, allowEditing: false },
                                { dataField: 'labelEn', caption: 'Label', allowEditing: false },
                                { dataField: 'baselineValue', caption: 'Baseline', dataType: 'number', width: 110 },
                                { dataField: 'targetValue', caption: 'Target', dataType: 'number', width: 110 }
                            ]
                        }).dxDataGrid('instance');
                        var row = $('<div class="epms-form-actions">').appendTo(el);
                        $('<div>').appendTo(row).dxButton({
                            text: 'Save Targets', icon: 'save', type: 'success',
                            onClick: function () {
                                grid.saveEditData().done(function () {
                                    epms.putJson('/api/v1/plan-designer/kpis/' + node.entityId + '/targets', {
                                        cycleId: state.cycleId,
                                        confirmLockedPlanEdit: true,
                                        targets: periods.map(function (p) { return { periodId: p.periodId, targetValue: p.targetValue, baselineValue: p.baselineValue }; })
                                    }).done(function () {
                                        epms.toast('Quarterly/period targets saved.');
                                        popup.dxPopup('hide');
                                        loadDesignerTree(state.cycleId);
                                    }).fail(function (xhr) { epms.toast(epms.apiError(xhr), 'error'); });
                                });
                            }
                        });
                        $('<div>').appendTo(row).dxButton({ text: 'Cancel', icon: 'close', onClick: function () { popup.dxPopup('hide'); } });
                    }
                }).dxPopup('show');
            });
        }
    }

    // Keyboard Undo / Redo bindings
    $(document).on('keydown', function (ev) {
        if ($(ev.target).is('input,textarea')) return;
        if ((ev.ctrlKey || ev.metaKey) && String(ev.key).toLowerCase() === 'z') {
            ev.preventDefault();
            if (ev.shiftKey) executeUndoRedo(true);
            else executeUndoRedo(false);
        } else if ((ev.ctrlKey || ev.metaKey) && String(ev.key).toLowerCase() === 'y') {
            ev.preventDefault();
            executeUndoRedo(true);
        }
    });

    if (epms.onGlobalFilterChange) {
        epms.onGlobalFilterChange(function () {
            renderTreeList();
            if (state.ganttVisible) renderGantt();
        });
    }

    $(function () {
        loadLookups().always(function () {
            loadDesignerTree(state.cycleId);
        });
    });
})();
