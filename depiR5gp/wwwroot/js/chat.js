(function () {
    'use strict';

    const root = document.getElementById('chat-root');
    if (!root) return;

    const currentUserId = parseInt(root.dataset.currentUserId, 10);
    const readOnly = root.dataset.readOnly === 'true';
    const isAdminView = root.dataset.admin === 'true';
    const conversationId = root.dataset.conversationId ? parseInt(root.dataset.conversationId, 10) : null;

    const PAGE_SIZE = 30;
    const MAX_FILES = 3;
    const STATUS_RANK = { Sent: 0, Delivered: 1, Seen: 2 };

    const els = {
        list: document.getElementById('chat-conversation-list'),
        messages: document.getElementById('chat-messages'),
        empty: document.getElementById('chat-thread-empty'),
        typing: document.getElementById('chat-typing'),
        form: document.getElementById('chat-form'),
        input: document.getElementById('chat-input'),
        attach: document.getElementById('chat-attach'),
        fileInput: document.getElementById('chat-file-input'),
        send: document.getElementById('chat-send'),
        older: document.getElementById('chat-load-older'),
        banner: document.getElementById('chat-connection')
    };

    const initialEl = document.getElementById('chat-initial-data');
    const thread = initialEl ? JSON.parse(initialEl.textContent) : null;
    const viewerId = thread ? thread.currentUserId : currentUserId;
    const senderNames = thread ? thread.senderNames || {} : {};

    const timeFmt = new Intl.DateTimeFormat(undefined, { hour: '2-digit', minute: '2-digit' });
    const dateFmt = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' });

    // ───────── helpers (textContent only, never innerHTML → no XSS) ─────────
    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text != null) node.textContent = text;
        return node;
    }

    function icon(id, className) {
        const ns = 'http://www.w3.org/2000/svg';
        const svg = document.createElementNS(ns, 'svg');
        svg.setAttribute('class', className);
        svg.setAttribute('fill', 'none');
        svg.setAttribute('stroke', 'currentColor');
        svg.setAttribute('viewBox', '0 0 24 24');
        const use = document.createElementNS(ns, 'use');
        use.setAttribute('href', '#' + id);
        svg.appendChild(use);
        return svg;
    }

    const fmtTime = iso => timeFmt.format(new Date(iso));
    const fmtListTime = iso => {
        const d = new Date(iso);
        return d.toDateString() === new Date().toDateString() ? timeFmt.format(d) : dateFmt.format(d);
    };

    function formatSize(bytes) {
        if (bytes < 1024) return bytes + ' B';
        if (bytes < 1024 * 1024) return (bytes / 1024).toFixed(0) + ' KB';
        return (bytes / (1024 * 1024)).toFixed(1) + ' MB';
    }

    function toast(message, type) {
        window.dispatchEvent(new CustomEvent('hc-toast', { detail: { message, type: type || 'info' } }));
    }

    function errorText(err) {
        const match = /HubException: (.*)$/.exec((err && err.message) || '');
        return match ? match[1] : 'Something went wrong. Please try again.';
    }

    function antiForgeryToken() {
        const input = document.querySelector('#__AjaxGlobalAntiForgeryForm input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function setBanner(text) {
        if (!els.banner) return;
        els.banner.textContent = text || '';
        els.banner.classList.toggle('hidden', !text);
        els.banner.classList.toggle('is-hidden', !text);
    }

    function dateKey(iso) {
        const d = new Date(iso);
        return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    }

    function formatDateLabel(iso) {
        const d = new Date(iso);
        const now = new Date();
        const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
        const target = new Date(d.getFullYear(), d.getMonth(), d.getDate());
        const diffDays = Math.round((today - target) / 86400000);
        if (diffDays === 0) return 'Today';
        if (diffDays === 1) return 'Yesterday';
        return d.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: d.getFullYear() !== now.getFullYear() ? 'numeric' : undefined });
    }

    // ───────── message rendering ─────────
    const nodes = new Map(); // messageId -> element

    function renderAttachment(a, mine) {
        if (a.isImage) {
            const link = el('a', 'hc-chat-thumb-link');
            link.href = a.url;
            link.target = '_blank';
            link.rel = 'noopener';
            const img = el('img', 'hc-chat-thumb');
            img.src = a.url;
            img.alt = a.fileName;
            img.loading = 'lazy';
            link.appendChild(img);
            return link;
        }
        const link = el('a', 'hc-chat-file-card');
        link.href = a.url;
        link.setAttribute('download', a.fileName);
        link.appendChild(icon('file-text', 'w-4 h-4 shrink-0'));
        const info = el('span', 'min-w-0');
        info.appendChild(el('span', 'block truncate font-semibold text-xs', a.fileName));
        info.appendChild(el('span', 'block text-[11px] opacity-75', formatSize(a.sizeBytes)));
        link.appendChild(info);
        return link;
    }

    function paintStatus(node, status) {
        const holder = node.querySelector('[data-status]');
        if (!holder) return;
        if ((STATUS_RANK[status] ?? 0) < (STATUS_RANK[holder.dataset.status] ?? 0)) return; // never downgrade
        holder.dataset.status = status;

        // Sent = single tick, Delivered = double tick (default color), Seen = double BLUE tick
        holder.replaceChildren(icon(status === 'Sent' ? 'check' : 'check-check', 'w-3.5 h-3.5'));
        holder.style.color = status === 'Seen' ? '#34B7F1' : '';
        holder.title = status;
    }

    function renderMessage(m) {
        const mine = m.senderUserId === viewerId;
        const wrap = el('div', 'hc-chat-msg-row ' + (mine ? 'is-mine' : 'is-theirs'));
        wrap.dataset.messageId = m.id;
        wrap.dataset.senderId = m.senderUserId;
        wrap.dataset.dateKey = dateKey(m.sentAt);
        wrap.dataset.sentAt = m.sentAt;
        wrap.dataset.mine = String(mine);

        const bubble = el('div', 'hc-chat-bubble');

        if (readOnly && senderNames[m.senderUserId]) {
            bubble.appendChild(el('p', 'text-[11px] font-bold opacity-80', senderNames[m.senderUserId]));
        }
        (m.attachments || []).forEach(a => bubble.appendChild(renderAttachment(a, mine)));
        if (m.text) bubble.appendChild(el('p', 'm-0', m.text));

        wrap.appendChild(bubble);

        const meta = el('div', 'hc-chat-msg-meta');
        meta.appendChild(el('span', null, fmtTime(m.sentAt)));
        if (mine || readOnly) {
            const status = el('span', 'hc-chat-msg-status');
            status.dataset.status = '';
            meta.appendChild(status);
        }
        wrap.appendChild(meta);

        paintStatus(wrap, m.status);
        return wrap;
    }

    function refreshGroupingAndDates() {
        if (!els.messages) return;
        els.messages.querySelectorAll('[data-date-pill]').forEach(p => p.remove());

        let prevSender = null;
        let prevDate = null;
        els.messages.querySelectorAll('[data-message-id]').forEach(row => {
            const key = row.dataset.dateKey;
            const sender = row.dataset.senderId;

            if (key !== prevDate) {
                const pill = el('div', 'hc-chat-date-pill', formatDateLabel(row.dataset.sentAt));
                pill.dataset.datePill = key;
                els.messages.insertBefore(pill, row);
                row.classList.remove('is-grouped');
                prevDate = key;
            } else {
                row.classList.toggle('is-grouped', sender === prevSender);
            }
            prevSender = sender;
        });
    }

    function isNearBottom() {
        const c = els.messages;
        return c.scrollHeight - c.scrollTop - c.clientHeight < 80;
    }

    function scrollToBottom() {
        els.messages.scrollTop = els.messages.scrollHeight;
    }

    function upsertMessage(m) {
        if (!els.messages || m.conversationId !== conversationId) return;
        if (els.empty) els.empty.classList.add('hidden');

        const existing = nodes.get(m.id);
        if (existing) { paintStatus(existing, m.status); return; }

        const stick = isNearBottom();
        const node = renderMessage(m);
        nodes.set(m.id, node);

        let before = null;
        for (const sibling of els.messages.querySelectorAll('[data-message-id]')) {
            if (parseInt(sibling.dataset.messageId, 10) > m.id) { before = sibling; break; }
        }
        els.messages.insertBefore(node, before);
        refreshGroupingAndDates();

        if (before === null && (stick || m.senderUserId === viewerId)) scrollToBottom();
    }

    function applyStatus(update, status) {
        if (update.conversationId !== conversationId) return;
        update.messageIds.forEach(id => { const n = nodes.get(id); if (n) paintStatus(n, status); });
    }

    // ───────── inbox list ─────────
    function badgeFor(item) { return item.querySelector('[data-unread-badge]'); }

    function setBadge(item, count) {
        const badge = badgeFor(item);
        if (!badge) return;
        badge.textContent = String(count);
        badge.dataset.count = String(count);
        badge.classList.toggle('hidden', count <= 0);
        badge.classList.toggle('is-hidden', count <= 0);
        badge.classList.toggle('inline-flex', count > 0);
        item.classList.toggle('has-unread', count > 0);
    }

    function clearBadge(convId) {
        if (!els.list) return;
        const item = els.list.querySelector('[data-conversation-item="' + convId + '"]');
        if (item) setBadge(item, 0);
    }

    function updateListItem(m) {
        if (!els.list) return;
        const item = els.list.querySelector('[data-conversation-item="' + m.conversationId + '"]');
        if (!item) {
            // brand-new conversation → reload the page unless the user is typing something
            if (!els.input || !els.input.value) window.location.reload();
            return;
        }
        const preview = item.querySelector('[data-last-preview]');
        if (preview) preview.textContent = m.text ? m.text : 'Attachment';
        const time = item.querySelector('[data-list-time]');
        if (time) { time.dataset.utc = m.sentAt; time.textContent = fmtListTime(m.sentAt); }

        const fromOther = m.senderUserId !== currentUserId;
        const watching = m.conversationId === conversationId && document.visibilityState === 'visible';
        if (fromOther && !watching) {
            const badge = badgeFor(item);
            setBadge(item, (badge ? parseInt(badge.dataset.count || '0', 10) : 0) + 1);
        }
        els.list.prepend(item);
    }

    document.querySelectorAll('[data-list-time]').forEach(t => {
        if (t.dataset.utc) t.textContent = fmtListTime(t.dataset.utc);
    });

    // ───────── SignalR ─────────
    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/chat')
        .withAutomaticReconnect([0, 1000, 3000, 5000, 10000, 20000])
        .build();

    function invokeQuiet(method, ...args) {
        if (connection.state !== signalR.HubConnectionState.Connected) return Promise.resolve();
        return connection.invoke(method, ...args).catch(() => { });
    }

    function markSeenIfVisible() {
        if (readOnly || conversationId == null) return;
        if (document.visibilityState !== 'visible') return;
        invokeQuiet('MarkSeen', conversationId);
        clearBadge(conversationId);
    }

    async function syncLatest() {
        const res = await fetch('/Chat/Messages?conversationId=' + conversationId, { credentials: 'same-origin' });
        if (res.ok) (await res.json()).forEach(upsertMessage);
    }

    async function afterConnected(isReconnect) {
        if (conversationId == null) return;
        try {
            await connection.invoke(isAdminView ? 'WatchConversation' : 'JoinConversation', conversationId);
            if (isReconnect) await syncLatest(); // pick up anything missed while offline
            markSeenIfVisible();
        } catch (err) {
            toast(errorText(err), 'error');
        }
    }

    connection.on('ReceiveMessage', m => {
        if (m.conversationId === conversationId) {
            upsertMessage(m);
            hideTyping();
            if (!readOnly && m.senderUserId !== viewerId) markSeenIfVisible();
        }
        updateListItem(m);
    });
    connection.on('MessagesDelivered', u => applyStatus(u, 'Delivered'));
    connection.on('MessagesSeen', u => applyStatus(u, 'Seen'));
    connection.on('UserTyping', p => {
        if (p.conversationId !== conversationId || p.userId === viewerId || !els.typing) return;
        clearTimeout(remoteTypingTimer);
        if (p.isTyping) {
            els.typing.classList.remove('hidden', 'is-hidden');
            remoteTypingTimer = setTimeout(hideTyping, 4000);
        } else {
            hideTyping();
        }
    });

    connection.onreconnecting(() => setBanner('Reconnecting…'));
    connection.onreconnected(async () => { setBanner(null); await afterConnected(true); });
    connection.onclose(() => { setBanner('Connection lost. Retrying…'); setTimeout(start, 5000); });

    async function start() {
        try {
            await connection.start();
            setBanner(null);
            await afterConnected(false);
        } catch {
            setBanner('Connecting…');
            setTimeout(start, 5000);
        }
    }

    // ───────── typing indicator ─────────
    let typingTimer = null;
    let remoteTypingTimer = null;
    let lastTypingSent = 0;

    function hideTyping() {
        if (els.typing) els.typing.classList.add('hidden', 'is-hidden');
    }

    function notifyTyping() {
        const now = Date.now();
        if (now - lastTypingSent > 2000) { // throttle: at most one event every 2s
            lastTypingSent = now;
            invokeQuiet('Typing', conversationId, true);
        }
        clearTimeout(typingTimer);
        typingTimer = setTimeout(() => {
            lastTypingSent = 0;
            invokeQuiet('Typing', conversationId, false);
        }, 3000);
    }

    // ───────── composer ─────────
    if (els.form && !readOnly) {
        function syncComposer() {
            els.input.style.height = 'auto';
            els.input.style.height = Math.min(els.input.scrollHeight, 140) + 'px';
            if (els.send) els.send.disabled = !els.input.value.trim();
        }

        els.input.addEventListener('input', () => {
            syncComposer();
            if (els.input.value.trim()) notifyTyping();
        });

        els.input.addEventListener('keydown', e => {
            if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
                e.preventDefault();
                if (els.input.value.trim()) els.form.requestSubmit();
            }
        });

        els.form.addEventListener('submit', async e => {
            e.preventDefault();
            const text = els.input.value.trim();
            if (!text) return;

            els.input.value = '';
            syncComposer();
            clearTimeout(typingTimer);
            lastTypingSent = 0;
            invokeQuiet('Typing', conversationId, false);

            try {
                // the message is rendered when ReceiveMessage comes back (same path for sender & receiver)
                await connection.invoke('SendMessage', conversationId, text);
            } catch (err) {
                els.input.value = text;
                syncComposer();
                toast(errorText(err), 'error');
            }
        });

        syncComposer();

        els.attach.addEventListener('click', () => els.fileInput.click());

        els.fileInput.addEventListener('change', async () => {
            const files = Array.from(els.fileInput.files);
            els.fileInput.value = '';
            if (!files.length) return;
            if (files.length > MAX_FILES) { toast('You can attach up to ' + MAX_FILES + ' files.', 'warning'); return; }

            const body = new FormData();
            body.append('conversationId', conversationId);
            body.append('text', els.input.value.trim());
            files.forEach(f => body.append('files', f));

            els.send.disabled = true;
            els.attach.disabled = true;
            try {
                const res = await fetch('/Chat/Upload', {
                    method: 'POST',
                    body,
                    credentials: 'same-origin',
                    headers: { 'RequestVerificationToken': antiForgeryToken() }
                });
                if (!res.ok) {
                    const data = await res.json().catch(() => ({}));
                    throw new Error(data.error || 'Upload failed.');
                }
                els.input.value = '';
                upsertMessage(await res.json());
            } catch (err) {
                toast(err.message, 'error');
            } finally {
                syncComposer();
                els.attach.disabled = false;
            }
        });
    }

    // ───────── older messages ─────────
    if (els.older) {
        els.older.addEventListener('click', async () => {
            const firstId = Math.min(...nodes.keys());
            const res = await fetch('/Chat/Messages?conversationId=' + conversationId + '&beforeId=' + firstId,
                { credentials: 'same-origin' });
            if (!res.ok) return;

            const older = await res.json();
            const previousHeight = els.messages.scrollHeight;
            older.forEach(upsertMessage);
            els.messages.scrollTop += els.messages.scrollHeight - previousHeight; // keep position
            if (older.length < PAGE_SIZE) els.older.classList.add('hidden');
        });
    }

    // ───────── boot ─────────
    if (thread) {
        thread.messages.forEach(upsertMessage);
        scrollToBottom();
        if (!thread.hasMore && els.older) els.older.classList.add('hidden');
    }

    document.addEventListener('visibilitychange', markSeenIfVisible);
    window.addEventListener('focus', markSeenIfVisible);
    start();
})();