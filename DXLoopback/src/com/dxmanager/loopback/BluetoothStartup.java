// SPDX-License-Identifier: Apache-2.0
package com.dxmanager.loopback;

import java.util.concurrent.atomic.AtomicBoolean;

/**
 * Startup-only Bluetooth media restoration for one hidden-preview DeX creation.
 * Remembers the single selected Bluetooth media route, waits for the owned DeX
 * display, and asks Samsung at most once to return media to that exact route.
 * Ported from the upstream DX Manager v3 NativeDex NativeBluetoothPreserver.
 */
final class BluetoothStartup {
    static final long WINDOW_MS = 4000;

    static final class Route {
        final int type;
        final int internalType;
        final String address;
        Route(int type, int internalType, String address) {
            this.type = type;
            this.internalType = internalType;
            this.address = address == null ? "" : address;
        }
        boolean same(Route other) {
            return other != null && type == other.type && internalType == other.internalType
                    && address.equals(other.address);
        }
        boolean bluetooth() { return bluetoothType(type); }
        /** Samsung DeX media route: TYPE_REMOTE_SUBMIX, AUDIO_DEVICE_OUT_REMOTE_SUBMIX, address "0". */
        boolean dex() { return type == 25 && internalType == 32768 && address.equals("0"); }
    }

    interface Platform {
        Route[] routes() throws Exception;
        Route[] connected() throws Exception;
        void listen(Runnable changed) throws Exception;
        void unlisten() throws Exception;
        int select(int internalType, String address) throws Exception;
    }

    interface Owned { boolean owned(); }

    /** Receives only fixed reason tokens; never device names or addresses. */
    interface Report {
        void info(String reason);
        void warn(String reason);
    }

    static boolean bluetoothType(int type) {
        return type == 7 || type == 8 || type == 23 || type == 26 || type == 27
                || type == 30 || type == 33 || type == 34 || type == 35;
    }

    private final Platform platform;
    private final Owned owned;
    private final Report report;
    private final AtomicBoolean changed = new AtomicBoolean();
    private Route target;
    private boolean finished;
    private boolean listening;
    private boolean ready;
    private long deadline;

    BluetoothStartup(Platform platform, Owned owned, Report report) {
        this.platform = platform;
        this.owned = owned;
        this.report = report;
    }

    private static Route single(Route[] routes) {
        return routes != null && routes.length == 1 ? routes[0] : null;
    }

    private boolean connected(Route route) throws Exception {
        Route[] outputs = platform.connected();
        if (outputs == null) return false;
        int matches = 0;
        for (Route output : outputs) if (route.same(output)) matches++;
        return matches == 1;
    }

    /** Call before the DeX connect request. Disabled: no query and no listener. */
    synchronized void capture(boolean enabled) {
        if (!enabled) { finished = true; return; }
        try {
            // Register first, then take a fresh snapshot. Callback threads only set a flag.
            listening = true;
            platform.listen(new Runnable() {
                @Override public void run() { changed.set(true); }
            });
            target = single(platform.routes());
            if (target == null || !target.bluetooth() || target.internalType <= 0
                    || target.address.isEmpty() || !connected(target)) {
                report.info("bluetooth_skip_no_selected_output");
                close();
                return;
            }
            report.info("bluetooth_captured");
        } catch (Exception e) { fail(); }
    }

    /** Call once the owned DeX display is identified, before the host is told READY. */
    synchronized void ready(long nowMs) {
        if (finished || target == null) return;
        ready = true;
        deadline = nowMs + WINDOW_MS;
        changed.set(true);
        tick(nowMs);
    }

    /** Called by the existing hold loop; queries audio only after a route event. */
    synchronized void tick(long nowMs) {
        if (finished || !ready) return;
        if (nowMs - deadline >= 0) { report.info("bluetooth_window_ended"); close(); return; }
        if (!changed.getAndSet(false)) return;
        try {
            if (!owned.owned()) { report.info("bluetooth_skip_not_owned"); close(); return; }
            Route current = single(platform.routes());
            if (target.same(current)) return;
            if (current == null || !current.dex()) { report.info("bluetooth_skip_other_output"); close(); return; }
            if (!connected(target)) { report.info("bluetooth_skip_disconnected"); close(); return; }
            // Never apply a queued DeX event after a newer manual route or display change.
            if (!current.same(single(platform.routes())) || !owned.owned()) {
                report.info("bluetooth_skip_changed");
                close();
                return;
            }
            finished = true; // At most one setter, including rejection or a lost Binder reply.
            int result = platform.select(target.internalType, target.address);
            report.info(result == 0 ? "bluetooth_restore_requested" : "bluetooth_restore_rejected");
            close();
        } catch (Exception e) { fail(); }
    }

    private void fail() {
        report.warn("bluetooth_unavailable");
        close();
    }

    synchronized void close() {
        finished = true;
        if (listening) {
            listening = false;
            try { platform.unlisten(); } catch (Exception ignored) { }
        }
        target = null;
    }
}
