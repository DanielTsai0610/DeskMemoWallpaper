(() => {
  'use strict';

  const DATA_STORAGE_KEY = 'deskmemo_pwa_data_v1';
  const SYNC_CONFIG_KEY = 'deskmemo_pwa_sync_v1';
  const THEME_STORAGE_KEY = 'deskmemo_pwa_theme_v1';
  const GIST_FILENAME = 'deskmemo-data.json';

  const pad2 = (n) => String(n).padStart(2, '0');
  const todayIso = () => {
    const d = new Date();
    return `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())}`;
  };
  const nowUtcIso = () => new Date().toISOString();
  const nowLocalDisplay = () => {
    const d = new Date();
    return `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())} ${pad2(d.getHours())}:${pad2(d.getMinutes())}`;
  };
  const genId = () => {
    if (window.crypto && crypto.randomUUID) return crypto.randomUUID().replace(/-/g, '').slice(0, 16);
    return Math.random().toString(36).slice(2, 10) + Date.now().toString(36);
  };

  function parseIsoMs(value, fallbackMs = 0) {
    if (!value) return fallbackMs;
    const ms = Date.parse(value);
    return Number.isFinite(ms) ? ms : fallbackMs;
  }

  function addDaysIso(iso, days) {
    const parts = String(iso || todayIso()).split('-').map(Number);
    const d = parts.length === 3 ? new Date(parts[0], parts[1] - 1, parts[2] + days) : new Date();
    return `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())}`;
  }

  function normalizeTodoDates(todo) {
    let s = String((todo && todo.StartDate) || '').trim();
    let e = String((todo && todo.DueDate) || '').trim();
    if (s && !e) {
      e = s;
      s = '';
    } else if (s && e) {
      if (s > e) {
        const tmp = s;
        s = e;
        e = tmp;
      }
      if (s === e) {
        s = '';
      }
    }
    return { StartDate: s, DueDate: e };
  }

  function todoEffectiveRange(todo) {
    const s = String((todo && todo.StartDate) || '').trim();
    const e = String((todo && todo.DueDate) || '').trim();
    if (s && !e) return { start: s, end: s };
    if (!s && e) return { start: e, end: e };
    if (s && e) return s <= e ? { start: s, end: e } : { start: e, end: s };
    return { start: '', end: '' };
  }

  function todoHasRange(todo) {
    const r = todoEffectiveRange(todo);
    return Boolean(r.start && r.end && r.start !== r.end);
  }

  function todoCoversDate(todo, iso) {
    if (!iso) return false;
    const r = todoEffectiveRange(todo);
    return Boolean(r.start && r.end && iso >= r.start && iso <= r.end);
  }

  function formatShortMd(iso, forceYear) {
    const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(iso || ''));
    if (!m) return String(iso || '');
    const y = Number(m[1]);
    const mo = Number(m[2]);
    const da = Number(m[3]);
    return forceYear ? `${y}/${mo}/${da}` : `${mo}/${da}`;
  }

  function formatTodoDateBadge(todo, today) {
    const r = todoEffectiveRange(todo);
    if (!r.start || !r.end) return '';
    if (r.start === r.end) {
      if (r.end === today) return '今天';
      if (r.end === addDaysIso(today, 1)) return '明天';
      if (r.end === addDaysIso(today, -1)) return '昨天';
      return formatShortMd(r.end, r.end.slice(0, 4) !== today.slice(0, 4));
    }
    const curYear = today.slice(0, 4);
    const showYear = r.start.slice(0, 4) !== r.end.slice(0, 4) || r.start.slice(0, 4) !== curYear;
    return `${formatShortMd(r.start, showYear)} 至 ${formatShortMd(r.end, showYear)}`;
  }

  function parseFlexibleDateInput(raw, refIso) {
    const refParts = String(refIso || todayIso()).split('-').map(Number);
    const refYear = refParts[0] || new Date().getFullYear();
    const refMonth = refParts[1] || (new Date().getMonth() + 1);
    const cleaned = String(raw || '').trim().replace(/[/.]/g, '-');
    if (!cleaned) return null;
    const parts = cleaned.split('-').filter(Boolean);
    if (parts.length < 1 || parts.length > 3) return null;

    let y = refYear;
    let m = refMonth;
    let d = 1;
    if (parts.length === 3) {
      y = Number(parts[0]);
      m = Number(parts[1]);
      d = Number(parts[2]);
      if (y >= 0 && y < 100) y += 2000;
    } else if (parts.length === 2) {
      m = Number(parts[0]);
      d = Number(parts[1]);
    } else {
      d = Number(parts[0]);
    }

    if (!Number.isInteger(y) || !Number.isInteger(m) || !Number.isInteger(d)) return null;
    if (y < 1900 || y > 2100 || m < 1 || m > 12 || d < 1) return null;
    const dt = new Date(y, m - 1, d);
    if (dt.getFullYear() !== y || dt.getMonth() !== m - 1 || dt.getDate() !== d) return null;
    return `${y}-${pad2(m)}-${pad2(d)}`;
  }

  function createDefaultData() {
    const today = todayIso();
    const nowUtc = nowUtcIso();
    const noteId = 'note-default-1';
    return {
      Todos: [
        {
          Id: genId(),
          Title: '與手機 DeskMemo 完成雲端配對',
          IsCompleted: false,
          IsImportant: true,
          StartDate: '',
          DueDate: today,
          CreatedAt: today,
          CompletedAt: '',
          UpdatedAt: nowUtc
        }
      ],
      Events: [
        {
          Id: genId(),
          Date: today,
          Time: '09:30',
          Title: '今日重點規劃',
          ColorKey: 'red',
          IsDone: false,
          UpdatedAt: nowUtc
        }
      ],
      Notes: [
        {
          Id: noteId,
          Title: '隨手記',
          Content: '這份筆記可透過私密 GitHub Gist 與 Windows 桌面雙向同步。',
          UpdatedAt: nowLocalDisplay(),
          SyncUpdatedAt: nowUtc
        }
      ],
      DeletedItems: [],
      ActiveNoteId: noteId,
      SyncedAt: ''
    };
  }

  function normalizeData(raw) {
    const fallback = createDefaultData();
    const data = raw && typeof raw === 'object' ? { ...raw } : fallback;
    const nowUtc = nowUtcIso();

    data.Todos = Array.isArray(data.Todos) ? data.Todos.map((t) => {
      const dates = normalizeTodoDates(t);
      return {
        Id: t.Id || genId(),
        Title: String(t.Title || ''),
        IsCompleted: Boolean(t.IsCompleted),
        IsImportant: Boolean(t.IsImportant),
        StartDate: dates.StartDate,
        DueDate: dates.DueDate,
        CreatedAt: String(t.CreatedAt || todayIso()),
        CompletedAt: String(t.CompletedAt || ''),
        UpdatedAt: t.UpdatedAt || nowUtc
      };
    }) : [];

    data.Events = Array.isArray(data.Events) ? data.Events.map((e) => ({
      Id: e.Id || genId(),
      Date: String(e.Date || todayIso()),
      Time: String(e.Time || '09:00'),
      Title: String(e.Title || ''),
      ColorKey: ['red', 'orange', 'blue', 'green', 'purple'].includes(e.ColorKey) ? e.ColorKey : 'blue',
      IsDone: Boolean(e.IsDone),
      UpdatedAt: e.UpdatedAt || nowUtc
    })) : [];

    data.Notes = Array.isArray(data.Notes) ? data.Notes.map((n) => ({
      Id: n.Id || genId(),
      Title: String(n.Title || '未命名'),
      Content: String(n.Content || ''),
      UpdatedAt: String(n.UpdatedAt || nowLocalDisplay()),
      SyncUpdatedAt: n.SyncUpdatedAt || nowUtc
    })) : [];

    data.DeletedItems = Array.isArray(data.DeletedItems) ? data.DeletedItems.filter((d) => d && d.Id).map((d) => ({
      Id: String(d.Id),
      DeletedAt: d.DeletedAt || nowUtc
    })) : [];

    if (!data.ActiveNoteId && data.Notes.length > 0) {
      data.ActiveNoteId = data.Notes[0].Id;
    }

    return data;
  }

  function loadLocalData() {
    try {
      const text = localStorage.getItem(DATA_STORAGE_KEY);
      if (!text) return createDefaultData();
      return normalizeData(JSON.parse(text));
    } catch {
      return createDefaultData();
    }
  }

  function saveLocalData(data) {
    localStorage.setItem(DATA_STORAGE_KEY, JSON.stringify(data));
  }

  function loadSyncConfig() {
    try {
      const text = localStorage.getItem(SYNC_CONFIG_KEY);
      if (!text) return { gistId: '', token: '', lastSyncAt: '' };
      const cfg = JSON.parse(text);
      return {
        gistId: String(cfg.gistId || '').trim(),
        token: String(cfg.token || '').trim(),
        lastSyncAt: String(cfg.lastSyncAt || '')
      };
    } catch {
      return { gistId: '', token: '', lastSyncAt: '' };
    }
  }

  function saveSyncConfig(cfg) {
    localStorage.setItem(SYNC_CONFIG_KEY, JSON.stringify(cfg));
  }

  function recordDeletion(data, id) {
    if (!id) return;
    const nowUtc = nowUtcIso();
    const existing = data.DeletedItems.find((d) => d.Id === id);
    if (existing) {
      existing.DeletedAt = nowUtc;
    } else {
      data.DeletedItems.push({ Id: id, DeletedAt: nowUtc });
    }
    if (data.DeletedItems.length > 600) {
      data.DeletedItems = data.DeletedItems
        .slice()
        .sort((a, b) => parseIsoMs(b.DeletedAt) - parseIsoMs(a.DeletedAt))
        .slice(0, 600);
    }
  }

  function mergeList(localList, remoteList, tombstones, getTimeStr) {
    const map = new Map();
    const addOrKeepNewer = (item) => {
      if (!item || !item.Id) return;
      const tMs = parseIsoMs(getTimeStr(item), 0);
      const delMs = tombstones.get(item.Id);
      if (delMs !== undefined && delMs >= tMs) return;

      const cur = map.get(item.Id);
      if (!cur || tMs > parseIsoMs(getTimeStr(cur), 0)) {
        map.set(item.Id, item);
      }
    };

    (localList || []).forEach(addOrKeepNewer);
    (remoteList || []).forEach(addOrKeepNewer);
    return Array.from(map.values());
  }

  function mergePayloads(local, remote) {
    const cutoff = Date.now() - 30 * 24 * 60 * 60 * 1000;
    const tombstones = new Map();
    const addDel = (d) => {
      if (!d || !d.Id) return;
      const ms = parseIsoMs(d.DeletedAt, 0);
      if (ms < cutoff) return;
      const prev = tombstones.get(d.Id);
      if (prev === undefined || ms > prev) tombstones.set(d.Id, ms);
    };

    (local.DeletedItems || []).forEach(addDel);
    (remote.DeletedItems || []).forEach(addDel);

    const todos = mergeList(local.Todos, remote.Todos, tombstones, (t) => t.UpdatedAt);
    const events = mergeList(local.Events, remote.Events, tombstones, (e) => e.UpdatedAt);
    let notes = mergeList(local.Notes, remote.Notes, tombstones, (n) => n.SyncUpdatedAt || n.UpdatedAt);

    if (notes.length === 0) {
      const nowUtc = nowUtcIso();
      notes = [{
        Id: genId(),
        Title: '隨手記',
        Content: '',
        UpdatedAt: nowLocalDisplay(),
        SyncUpdatedAt: nowUtc
      }];
    }

    let activeNoteId = local.ActiveNoteId || remote.ActiveNoteId || notes[0].Id;
    if (!notes.some((n) => n.Id === activeNoteId)) {
      activeNoteId = notes[0].Id;
    }

    const deletedItems = Array.from(tombstones.entries()).map(([Id, ms]) => ({
      Id,
      DeletedAt: new Date(ms).toISOString()
    }));

    return {
      Todos: todos,
      Events: events,
      Notes: notes,
      DeletedItems: deletedItems,
      ActiveNoteId: activeNoteId,
      SyncedAt: nowUtcIso()
    };
  }

  // App state
  let hasLocalEdits = localStorage.getItem(DATA_STORAGE_KEY) !== null;
  let appData = loadLocalData();
  let syncConfig = loadSyncConfig();
  let todoFilter = 'all';
  let addImportant = false;
  let addDateOpen = false;
  let calYear = new Date().getFullYear();
  let calMonth = new Date().getMonth(); // 0-indexed
  let selectedDate = todayIso();
  let selectedEventColor = 'red';
  let syncInProgress = false;
  let syncDebounceTimer = null;
  let toastTimer = null;

  // DOM helpers
  const $ = (id) => document.getElementById(id);

  function showToast(msg) {
    const el = $('toastBanner');
    el.textContent = msg;
    el.classList.remove('hidden');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.add('hidden'), 2400);
  }

  function setSyncUiState(mode, text, detail) {
    const dot = $('syncDot');
    dot.className = 'sync-dot' + (mode ? ' ' + mode : '');
    $('syncStatusText').textContent = text;
    if (detail) {
      $('syncDetailBox').textContent = detail;
    }
  }

  function applyTheme(theme) {
    const mode = theme === 'dark' ? 'dark' : 'light';
    document.documentElement.setAttribute('data-theme', mode);
    $('themeToggleBtn').textContent = mode === 'dark' ? '🌙' : '☀️';
    $('themeColorMeta').setAttribute('content', mode === 'dark' ? '#14161A' : '#EAE6DC');
    localStorage.setItem(THEME_STORAGE_KEY, mode);
  }

  function commitLocalChange(skipSync = false) {
    hasLocalEdits = true;
    saveLocalData(appData);
    renderAll();
    if (!skipSync && syncConfig.gistId && syncConfig.token) {
      clearTimeout(syncDebounceTimer);
      syncDebounceTimer = setTimeout(() => syncWithGist(true), 1400);
    }
  }

  // Rendering
  function renderHeader() {
    $('headerDayBadge').textContent = String(new Date().getDate());
  }

  function renderTodos() {
    const today = todayIso();
    const openCount = appData.Todos.filter((t) => !t.IsCompleted).length;
    $('todoSummaryText').textContent = `${openCount} 項待完成 · 共 ${appData.Todos.length} 項`;

    let list = appData.Todos.slice();
    if (todoFilter === 'open') list = list.filter((t) => !t.IsCompleted);
    else if (todoFilter === 'today') list = list.filter((t) => todoCoversDate(t, today));
    else if (todoFilter === 'done') list = list.filter((t) => t.IsCompleted);

    list.sort((a, b) => {
      if (a.IsCompleted !== b.IsCompleted) return a.IsCompleted ? 1 : -1;
      if (a.IsImportant !== b.IsImportant) return a.IsImportant ? -1 : 1;
      return parseIsoMs(b.UpdatedAt) - parseIsoMs(a.UpdatedAt);
    });

    const container = $('todoList');
    container.innerHTML = '';

    if (list.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'glass-card empty-state';
      empty.textContent = '目前沒有符合條件的待辦項目。';
      container.appendChild(empty);
      return;
    }

    list.forEach((todo) => {
      const card = document.createElement('div');
      card.className = 'glass-card todo-item' + (todo.IsCompleted ? ' done' : '');

      const checkBtn = document.createElement('button');
      checkBtn.type = 'button';
      checkBtn.className = 'todo-check';
      checkBtn.textContent = todo.IsCompleted ? '✓' : '';
      checkBtn.setAttribute('aria-label', '切換完成狀態');
      checkBtn.addEventListener('click', () => {
        todo.IsCompleted = !todo.IsCompleted;
        todo.CompletedAt = todo.IsCompleted ? todayIso() : '';
        todo.UpdatedAt = nowUtcIso();
        commitLocalChange();
      });

      const body = document.createElement('div');
      body.className = 'todo-body';

      const title = document.createElement('div');
      title.className = 'todo-title';
      title.textContent = todo.Title;
      title.addEventListener('click', () => {
        const next = window.prompt('編輯待辦內容：', todo.Title);
        if (next !== null && next.trim()) {
          todo.Title = next.trim();
          todo.UpdatedAt = nowUtcIso();
          commitLocalChange();
        }
      });
      body.appendChild(title);

      const dateBadgeText = formatTodoDateBadge(todo, today);
      if (todo.IsImportant || dateBadgeText) {
        const meta = document.createElement('div');
        meta.className = 'todo-meta';
        if (todo.IsImportant) {
          const imp = document.createElement('span');
          imp.className = 'meta-badge important';
          imp.textContent = '重要';
          meta.appendChild(imp);
        }
        if (dateBadgeText) {
          const dateBadge = document.createElement('span');
          dateBadge.className = 'meta-badge clickable' + (todoHasRange(todo) ? ' range' : '');
          dateBadge.textContent = `📅 ${dateBadgeText}`;
          dateBadge.title = '點擊設定單日或日期區間';
          dateBadge.addEventListener('click', () => promptEditTodoDate(todo));
          meta.appendChild(dateBadge);
        }
        body.appendChild(meta);
      }

      const actions = document.createElement('div');
      actions.className = 'todo-actions';

      const dateBtn = document.createElement('button');
      dateBtn.type = 'button';
      dateBtn.className = 'mini-action-btn';
      dateBtn.textContent = '📅';
      dateBtn.title = '設定日期或區間';
      dateBtn.addEventListener('click', () => promptEditTodoDate(todo));

      const impBtn = document.createElement('button');
      impBtn.type = 'button';
      impBtn.className = 'mini-action-btn';
      impBtn.textContent = todo.IsImportant ? '★' : '☆';
      impBtn.title = '切換重要';
      impBtn.addEventListener('click', () => {
        todo.IsImportant = !todo.IsImportant;
        todo.UpdatedAt = nowUtcIso();
        commitLocalChange();
      });

      const delBtn = document.createElement('button');
      delBtn.type = 'button';
      delBtn.className = 'mini-action-btn';
      delBtn.textContent = '✕';
      delBtn.title = '刪除';
      delBtn.addEventListener('click', () => {
        appData.Todos = appData.Todos.filter((t) => t.Id !== todo.Id);
        recordDeletion(appData, todo.Id);
        commitLocalChange();
      });

      actions.append(dateBtn, impBtn, delBtn);
      card.append(checkBtn, body, actions);
      container.appendChild(card);
    });
  }

  function promptEditTodoDate(todo) {
    const r = todoEffectiveRange(todo);
    const curVal = r.start ? (r.start === r.end ? r.start : `${r.start} 至 ${r.end}`) : '';
    const next = window.prompt('設定單日或區間（例如 12-1 或 12-1 至 12-6，留空則不限期）：', curVal);
    if (next === null) return;
    const trimmed = next.trim();
    if (!trimmed) {
      todo.StartDate = '';
      todo.DueDate = '';
    } else {
      const rangeParts = trimmed.split(/\s*(?:至|到|~|～|to)\s*/i).filter(Boolean);
      if (rangeParts.length >= 2) {
        const ref = r.start || todayIso();
        const sIso = parseFlexibleDateInput(rangeParts[0], ref);
        const eIso = parseFlexibleDateInput(rangeParts[1], sIso || ref);
        if (!sIso || !eIso) {
          showToast('日期格式不正確，請輸入如 12-1 至 12-6');
          return;
        }
        const norm = normalizeTodoDates({ StartDate: sIso, DueDate: eIso });
        todo.StartDate = norm.StartDate;
        todo.DueDate = norm.DueDate;
      } else {
        const singleIso = parseFlexibleDateInput(trimmed, r.start || todayIso());
        if (!singleIso) {
          showToast('日期格式不正確，請輸入如 12-1 或 2026-12-01');
          return;
        }
        todo.StartDate = '';
        todo.DueDate = singleIso;
      }
    }
    todo.UpdatedAt = nowUtcIso();
    commitLocalChange();
  }

  function renderCalendar() {
    $('calYearLabel').textContent = String(calYear);
    $('calMonthLabel').textContent = `${calMonth + 1}月`;

    const grid = $('calGrid');
    grid.innerHTML = '';

    const firstDay = new Date(calYear, calMonth, 1);
    const startWeekday = firstDay.getDay();
    const startDate = new Date(calYear, calMonth, 1 - startWeekday);
    const today = todayIso();

    const eventDotsByDate = new Map();
    appData.Events.forEach((ev) => {
      if (!eventDotsByDate.has(ev.Date)) eventDotsByDate.set(ev.Date, []);
      eventDotsByDate.get(ev.Date).push(ev.ColorKey || 'blue');
    });

    for (let i = 0; i < 42; i++) {
      const cellDate = new Date(startDate.getFullYear(), startDate.getMonth(), startDate.getDate() + i);
      const iso = `${cellDate.getFullYear()}-${pad2(cellDate.getMonth() + 1)}-${pad2(cellDate.getDate())}`;

      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'cal-cell';
      if (cellDate.getMonth() !== calMonth) btn.classList.add('other-month');
      if (iso === today) btn.classList.add('today');
      if (iso === selectedDate) btn.classList.add('selected');

      const num = document.createElement('span');
      num.className = 'cal-day-num';
      num.textContent = String(cellDate.getDate());

      const dots = document.createElement('div');
      dots.className = 'cal-dots';
      const colors = (eventDotsByDate.get(iso) || []).slice(0, 3);
      const dayTodos = appData.Todos.filter((td) => !td.IsCompleted && todoCoversDate(td, iso));
      const hasRangeTodo = dayTodos.some((td) => todoHasRange(td));
      const hasSingleTodo = dayTodos.some((td) => !todoHasRange(td));

      colors.forEach((c) => {
        const d = document.createElement('span');
        d.className = `cal-dot dot-${c}`;
        dots.appendChild(d);
      });
      if (hasSingleTodo && colors.length < 3) {
        const d = document.createElement('span');
        d.className = 'cal-dot dot-orange';
        dots.appendChild(d);
      }

      const rangeBar = document.createElement('span');
      rangeBar.className = 'cal-range-underline' + (hasRangeTodo ? ' active' : '');

      btn.append(num, dots, rangeBar);
      btn.addEventListener('click', () => {
        selectedDate = iso;
        if (cellDate.getMonth() !== calMonth || cellDate.getFullYear() !== calYear) {
          calYear = cellDate.getFullYear();
          calMonth = cellDate.getMonth();
        }
        renderCalendar();
        renderAgenda();
      });

      grid.appendChild(btn);
    }

    renderAgenda();
  }

  function renderAgenda() {
    const isToday = selectedDate === todayIso();
    $('selectedDateTitle').textContent = isToday ? '今日行程' : `${selectedDate} 行程`;

    const events = appData.Events
      .filter((e) => e.Date === selectedDate)
      .sort((a, b) => (a.Time || '').localeCompare(b.Time || ''));
    const linkedTodos = appData.Todos.filter((t) => todoCoversDate(t, selectedDate));

    $('selectedDateSub').textContent = `${events.length} 筆行程 · ${linkedTodos.length} 筆綁定待辦`;

    const list = $('agendaList');
    list.innerHTML = '';

    if (events.length === 0 && linkedTodos.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'empty-state';
      empty.textContent = '這天還沒有行程，點右上角即可新增。';
      list.appendChild(empty);
      return;
    }

    events.forEach((ev) => {
      const row = document.createElement('div');
      row.className = 'agenda-item' + (ev.IsDone ? ' done' : '');

      const bar = document.createElement('span');
      bar.className = `agenda-bar dot-${ev.ColorKey || 'blue'}`;

      const main = document.createElement('div');
      main.className = 'agenda-main';
      main.addEventListener('click', () => {
        ev.IsDone = !ev.IsDone;
        ev.UpdatedAt = nowUtcIso();
        commitLocalChange();
      });

      const title = document.createElement('div');
      title.className = 'agenda-title';
      title.textContent = ev.Title;

      const time = document.createElement('div');
      time.className = 'agenda-time';
      time.textContent = ev.Time || '全天';

      main.append(title, time);

      const delBtn = document.createElement('button');
      delBtn.type = 'button';
      delBtn.className = 'mini-action-btn';
      delBtn.textContent = '✕';
      delBtn.addEventListener('click', () => {
        appData.Events = appData.Events.filter((x) => x.Id !== ev.Id);
        recordDeletion(appData, ev.Id);
        commitLocalChange();
      });

      row.append(bar, main, delBtn);
      list.appendChild(row);
    });

    linkedTodos.forEach((td) => {
      const row = document.createElement('div');
      row.className = 'agenda-item' + (td.IsCompleted ? ' done' : '');

      const bar = document.createElement('span');
      bar.className = 'agenda-bar dot-orange';

      const main = document.createElement('div');
      main.className = 'agenda-main';
      main.addEventListener('click', () => {
        td.IsCompleted = !td.IsCompleted;
        td.CompletedAt = td.IsCompleted ? todayIso() : '';
        td.UpdatedAt = nowUtcIso();
        commitLocalChange();
      });

      const title = document.createElement('div');
      title.className = 'agenda-title';
      title.textContent = `[待辦] ${td.Title}`;

      const time = document.createElement('div');
      time.className = 'agenda-time';
      const statusText = td.IsCompleted ? '已完成' : '點擊可勾選完成';
      time.textContent = todoHasRange(td) ? `📅 ${formatTodoDateBadge(td, todayIso())} · ${statusText}` : statusText;

      main.append(title, time);
      row.append(bar, main);
      list.appendChild(row);
    });
  }

  function renderNotes() {
    if (appData.Notes.length === 0) {
      appData.Notes.push({
        Id: genId(),
        Title: '隨手記',
        Content: '',
        UpdatedAt: nowLocalDisplay(),
        SyncUpdatedAt: nowUtcIso()
      });
    }

    let active = appData.Notes.find((n) => n.Id === appData.ActiveNoteId);
    if (!active) {
      active = appData.Notes[0];
      appData.ActiveNoteId = active.Id;
    }

    const strip = $('noteTabsStrip');
    strip.innerHTML = '';
    appData.Notes.forEach((n) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'note-tab-btn' + (n.Id === active.Id ? ' active' : '');
      btn.textContent = n.Title || '未命名';
      btn.addEventListener('click', () => {
        appData.ActiveNoteId = n.Id;
        saveLocalData(appData);
        renderNotes();
      });
      strip.appendChild(btn);
    });

    if ($('noteTitleInput').value !== active.Title) {
      $('noteTitleInput').value = active.Title;
    }
    if ($('noteContentArea').value !== active.Content) {
      $('noteContentArea').value = active.Content;
    }
    $('noteMetaText').textContent = `更新時間：${active.UpdatedAt || '剛剛'}`;
    $('deleteNoteBtn').disabled = appData.Notes.length <= 1;
  }

  function renderSyncView() {
    $('gistIdInput').value = syncConfig.gistId;
    $('githubTokenInput').value = syncConfig.token;
    if (syncConfig.gistId && syncConfig.token) {
      const last = syncConfig.lastSyncAt ? new Date(syncConfig.lastSyncAt).toLocaleString() : '尚未同步';
      setSyncUiState('ok', '已連線雲端', `Gist ID: ${syncConfig.gistId}\n最近同步：${last}`);
    } else {
      setSyncUiState('', '本機離線', '尚未設定雲端同步。資料暫存於本機瀏覽器。');
    }
  }

  function renderAll() {
    renderHeader();
    renderTodos();
    renderCalendar();
    renderNotes();
  }

  // GitHub Gist Sync
  async function syncWithGist(isAuto = false) {
    if (syncInProgress) return;
    if (!syncConfig.gistId || !syncConfig.token) {
      if (!isAuto) showToast('請先完成雲端配對設定');
      return;
    }

    syncInProgress = true;
    setSyncUiState('busy', '同步中...', '正在與私密 GitHub Gist 雙向合併資料...');

    try {
      const headers = {
        'Authorization': `Bearer ${syncConfig.token}`,
        'Accept': 'application/vnd.github+json'
      };

      const res = await fetch(`https://api.github.com/gists/${encodeURIComponent(syncConfig.gistId)}?t=${Date.now()}`, {
        method: 'GET',
        headers
      });
      if (!res.ok) {
        throw new Error(`讀取失敗 HTTP ${res.status}`);
      }

      const gist = await res.json();
      const fileObj = gist.files && gist.files[GIST_FILENAME];
      const hasRemoteContent = Boolean(fileObj && fileObj.content && fileObj.content.trim());
      let remotePayload = createDefaultData();
      if (hasRemoteContent) {
        remotePayload = normalizeData(JSON.parse(fileObj.content));
      }

      let pushNeeded = !hasRemoteContent;
      if (!hasLocalEdits && hasRemoteContent) {
        appData = normalizeData(remotePayload);
        hasLocalEdits = true;
        saveLocalData(appData);
        pushNeeded = false;
      } else {
        const merged = mergePayloads(appData, remotePayload);
        const nextData = normalizeData(merged);
        if (hasRemoteContent) {
          const sortById = (arr) => (arr || []).slice().sort((a, b) => String(a.Id || '').localeCompare(String(b.Id || '')));
          const payloadDiffKey = (p) => JSON.stringify({
            Todos: sortById(p.Todos),
            Events: sortById(p.Events),
            Notes: sortById(p.Notes),
            DeletedItems: sortById(p.DeletedItems),
            ActiveNoteId: p.ActiveNoteId || ''
          });
          pushNeeded = payloadDiffKey(nextData) !== payloadDiffKey(remotePayload);
        } else {
          pushNeeded = true;
        }
        appData = nextData;
        hasLocalEdits = true;
        saveLocalData(appData);
      }

      if (pushNeeded) {
        const patchRes = await fetch(`https://api.github.com/gists/${encodeURIComponent(syncConfig.gistId)}`, {
          method: 'PATCH',
          headers: {
            ...headers,
            'Content-Type': 'application/json'
          },
          body: JSON.stringify({
            files: {
              [GIST_FILENAME]: {
                content: JSON.stringify(appData, null, 2)
              }
            }
          })
        });

        if (!patchRes.ok) {
          throw new Error(`上傳失敗 HTTP ${patchRes.status}`);
        }
      }

      syncConfig.lastSyncAt = nowUtcIso();
      saveSyncConfig(syncConfig);
      renderAll();
      setSyncUiState(
        'ok',
        '已同步',
        `最近同步：${new Date(syncConfig.lastSyncAt).toLocaleString()} · 待辦 ${appData.Todos.length} · 行程 ${appData.Events.length} · 記事 ${appData.Notes.length}`
      );
      if (!isAuto) showToast('雲端同步完成');
    } catch (err) {
      setSyncUiState('err', '同步失敗', `同步錯誤：${err.message || err}`);
      if (!isAuto) showToast(`同步失敗：${err.message || err}`);
    } finally {
      syncInProgress = false;
    }
  }

  // Event listeners
  function bindEvents() {
    // Tabs
    document.querySelectorAll('.nav-item').forEach((btn) => {
      btn.addEventListener('click', () => {
        const target = btn.dataset.tab;
        document.querySelectorAll('.nav-item').forEach((b) => b.classList.toggle('active', b === btn));
        document.querySelectorAll('.tab-view').forEach((v) => v.classList.toggle('active', v.id === `view-${target}`));
      });
    });

    $('syncStatusPill').addEventListener('click', () => {
      document.querySelector('.nav-item[data-tab="sync"]').click();
    });

    $('quickSyncBtn').addEventListener('click', () => syncWithGist(false));

    $('themeToggleBtn').addEventListener('click', () => {
      const current = document.documentElement.getAttribute('data-theme');
      applyTheme(current === 'dark' ? 'light' : 'dark');
    });

    // Todos
    $('todoImportantToggle').addEventListener('click', () => {
      addImportant = !addImportant;
      $('todoImportantToggle').classList.toggle('active', addImportant);
    });

    $('todoDateToggle').addEventListener('click', () => {
      addDateOpen = !addDateOpen;
      $('todoDateToggle').classList.toggle('active', addDateOpen);
      $('todoDateRow').classList.toggle('hidden', !addDateOpen);
      if (addDateOpen && !$('todoStartDateInput').value && !$('todoDueDateInput').value) {
        const base = todayIso();
        $('todoStartDateInput').value = base;
        $('todoDueDateInput').value = base;
      }
    });

    const applyMobileRangePreset = (days) => {
      const base = $('todoStartDateInput').value || $('todoDueDateInput').value || todayIso();
      $('todoStartDateInput').value = base;
      $('todoDueDateInput').value = addDaysIso(base, days);
    };
    $('todoRangePreset3').addEventListener('click', () => applyMobileRangePreset(3));
    $('todoRangePreset5').addEventListener('click', () => applyMobileRangePreset(5));

    $('todoClearDateBtn').addEventListener('click', () => {
      $('todoStartDateInput').value = '';
      $('todoDueDateInput').value = '';
      addDateOpen = false;
      $('todoDateToggle').classList.remove('active');
      $('todoDateRow').classList.add('hidden');
    });

    $('todoAddForm').addEventListener('submit', (e) => {
      e.preventDefault();
      const title = $('todoInput').value.trim();
      if (!title) return;
      let startDate = '';
      let dueDate = '';
      if (addDateOpen) {
        const rawStart = $('todoStartDateInput').value;
        const rawEnd = $('todoDueDateInput').value;
        const norm = normalizeTodoDates({
          StartDate: rawStart || rawEnd || todayIso(),
          DueDate: rawEnd || rawStart || todayIso()
        });
        startDate = norm.StartDate;
        dueDate = norm.DueDate;
      }

      appData.Todos.unshift({
        Id: genId(),
        Title: title,
        IsCompleted: false,
        IsImportant: addImportant,
        StartDate: startDate,
        DueDate: dueDate,
        CreatedAt: todayIso(),
        CompletedAt: '',
        UpdatedAt: nowUtcIso()
      });

      $('todoInput').value = '';
      addImportant = false;
      $('todoImportantToggle').classList.remove('active');
      addDateOpen = false;
      $('todoStartDateInput').value = '';
      $('todoDueDateInput').value = '';
      $('todoDateToggle').classList.remove('active');
      $('todoDateRow').classList.add('hidden');
      commitLocalChange();
    });

    $('clearCompletedBtn').addEventListener('click', () => {
      const removed = appData.Todos.filter((t) => t.IsCompleted);
      if (removed.length === 0) return;
      removed.forEach((t) => recordDeletion(appData, t.Id));
      appData.Todos = appData.Todos.filter((t) => !t.IsCompleted);
      commitLocalChange();
      showToast(`已清除 ${removed.length} 項已完成`);
    });

    document.querySelectorAll('#todoFilters .filter-pill').forEach((pill) => {
      pill.addEventListener('click', () => {
        todoFilter = pill.dataset.filter;
        document.querySelectorAll('#todoFilters .filter-pill').forEach((p) => p.classList.toggle('active', p === pill));
        renderTodos();
      });
    });

    // Calendar
    $('calPrevBtn').addEventListener('click', () => {
      calMonth -= 1;
      if (calMonth < 0) { calMonth = 11; calYear -= 1; }
      renderCalendar();
    });
    $('calNextBtn').addEventListener('click', () => {
      calMonth += 1;
      if (calMonth > 11) { calMonth = 0; calYear += 1; }
      renderCalendar();
    });
    $('calTodayBtn').addEventListener('click', () => {
      const now = new Date();
      calYear = now.getFullYear();
      calMonth = now.getMonth();
      selectedDate = todayIso();
      renderCalendar();
    });

    $('openAddEventBtn').addEventListener('click', () => {
      $('eventAddForm').classList.toggle('hidden');
      if (!$('eventAddForm').classList.contains('hidden')) {
        $('eventTitleInput').focus();
      }
    });
    $('cancelEventBtn').addEventListener('click', () => {
      $('eventAddForm').classList.add('hidden');
    });

    document.querySelectorAll('#eventColorPicker .color-dot').forEach((dot) => {
      dot.addEventListener('click', () => {
        selectedEventColor = dot.dataset.color;
        document.querySelectorAll('#eventColorPicker .color-dot').forEach((d) => d.classList.toggle('active', d === dot));
      });
    });

    $('eventAddForm').addEventListener('submit', (e) => {
      e.preventDefault();
      const title = $('eventTitleInput').value.trim();
      if (!title) return;
      appData.Events.push({
        Id: genId(),
        Date: selectedDate,
        Time: $('eventTimeInput').value || '09:00',
        Title: title,
        ColorKey: selectedEventColor,
        IsDone: false,
        UpdatedAt: nowUtcIso()
      });
      $('eventTitleInput').value = '';
      $('eventAddForm').classList.add('hidden');
      commitLocalChange();
    });

    // Notes
    let noteEditTimer = null;
    const handleNoteEdit = () => {
      const active = appData.Notes.find((n) => n.Id === appData.ActiveNoteId);
      if (!active) return;
      active.Title = $('noteTitleInput').value.trim() || '未命名';
      active.Content = $('noteContentArea').value;
      active.UpdatedAt = nowLocalDisplay();
      active.SyncUpdatedAt = nowUtcIso();
      $('noteMetaText').textContent = `更新時間：${active.UpdatedAt}`;
      clearTimeout(noteEditTimer);
      noteEditTimer = setTimeout(() => commitLocalChange(), 450);
    };

    $('noteTitleInput').addEventListener('input', handleNoteEdit);
    $('noteContentArea').addEventListener('input', handleNoteEdit);

    $('addNoteTabBtn').addEventListener('click', () => {
      const n = {
        Id: genId(),
        Title: `記事 ${appData.Notes.length + 1}`,
        Content: '',
        UpdatedAt: nowLocalDisplay(),
        SyncUpdatedAt: nowUtcIso()
      };
      appData.Notes.push(n);
      appData.ActiveNoteId = n.Id;
      commitLocalChange();
    });

    $('deleteNoteBtn').addEventListener('click', () => {
      if (appData.Notes.length <= 1) return;
      const targetId = appData.ActiveNoteId;
      appData.Notes = appData.Notes.filter((n) => n.Id !== targetId);
      recordDeletion(appData, targetId);
      appData.ActiveNoteId = appData.Notes[0].Id;
      commitLocalChange();
    });

    // Pairing & Sync Settings
    $('applyPairingBtn').addEventListener('click', () => {
      let raw = $('pairingCodeInput').value.trim();
      if (!raw) {
        showToast('請先貼上配對碼');
        return;
      }
      if (raw.startsWith('dmw://')) raw = raw.slice(6);
      const parts = raw.split('|');
      if (parts.length !== 2 || !parts[0].trim() || !parts[1].trim()) {
        showToast('配對碼格式錯誤，應為 dmw://gist_id|token');
        return;
      }
      syncConfig.gistId = parts[0].trim();
      syncConfig.token = parts[1].trim();
      saveSyncConfig(syncConfig);
      $('pairingCodeInput').value = '';
      renderSyncView();
      syncWithGist(false);
    });

    $('saveAndSyncBtn').addEventListener('click', () => {
      syncConfig.gistId = $('gistIdInput').value.trim();
      syncConfig.token = $('githubTokenInput').value.trim();
      saveSyncConfig(syncConfig);
      renderSyncView();
      syncWithGist(false);
    });

    $('disconnectSyncBtn').addEventListener('click', () => {
      syncConfig = { gistId: '', token: '', lastSyncAt: '' };
      saveSyncConfig(syncConfig);
      renderSyncView();
      showToast('已清除雲端同步設定');
    });

    document.addEventListener('visibilitychange', () => {
      if (!document.hidden && syncConfig.gistId && syncConfig.token) {
        syncWithGist(true);
      }
    });
  }

  // Init
  applyTheme(localStorage.getItem(THEME_STORAGE_KEY) || 'light');
  bindEvents();
  renderAll();
  renderSyncView();

  if (syncConfig.gistId && syncConfig.token) {
    syncWithGist(true);
  }

  if ('serviceWorker' in navigator) {
    window.addEventListener('load', () => {
      navigator.serviceWorker.register('./sw.js').catch(() => {});
    });
  }
})();
