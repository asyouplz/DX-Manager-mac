// SPDX-License-Identifier: Apache-2.0
package com.dxmanager.loopback;

import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.atomic.AtomicBoolean;

/** Host-only checks for startup Bluetooth restoration, ported from upstream NativeDex tests. */
final class BluetoothStartupTests {
    private static int passed;
    private static void check(boolean ok, String name) {
        if (!ok) throw new AssertionError(name);
        passed++;
        System.out.println("PASS " + name);
    }

    static final BluetoothStartup.Route BT = new BluetoothStartup.Route(8, 128, "test-headset");
    static final BluetoothStartup.Route OTHER = new BluetoothStartup.Route(8, 128, "other-headset");
    static final BluetoothStartup.Route DEX = new BluetoothStartup.Route(25, 32768, "0");
    static final BluetoothStartup.Route PHONE = new BluetoothStartup.Route(2, 2, "");

    static final class Platform implements BluetoothStartup.Platform {
        BluetoothStartup.Route[] current = { BT };
        BluetoothStartup.Route[] outputs = { PHONE, BT };
        Runnable callback;
        int reads, listens, unlistens, selects, result;
        boolean failListener, failSelect;
        Runnable beforeRead;
        int triggerRead = -1;
        int selectedType;
        String selectedAddress;
        @Override public BluetoothStartup.Route[] routes() {
            reads++;
            if (reads == triggerRead && beforeRead != null) beforeRead.run();
            return current;
        }
        @Override public BluetoothStartup.Route[] connected() { return outputs; }
        @Override public void listen(Runnable changed) throws Exception {
            callback = changed; listens++;
            if (failListener) throw new Exception("unavailable");
        }
        @Override public void unlisten() { callback = null; unlistens++; }
        @Override public int select(int internalType, String address) throws Exception {
            selects++; selectedType = internalType; selectedAddress = address;
            if (failSelect) throw new Exception("reply lost");
            return result;
        }
        void change(BluetoothStartup.Route... value) { current = value; if (callback != null) callback.run(); }
    }

    static final class Log implements BluetoothStartup.Report {
        final List<String> lines = new ArrayList<String>();
        @Override public void info(String reason) { lines.add("INFO " + reason); }
        @Override public void warn(String reason) { lines.add("WARN " + reason); }
    }

    private static BluetoothStartup make(Platform p, final AtomicBoolean owned, Log log) {
        return new BluetoothStartup(p, new BluetoothStartup.Owned() {
            @Override public boolean owned() { return owned.get(); }
        }, log);
    }

    static int run() {
        AtomicBoolean owned = new AtomicBoolean(true);
        Log log = new Log();
        Platform p = new Platform();
        BluetoothStartup b = make(p, owned, log);
        b.capture(false); b.ready(0); b.tick(10);
        check(p.reads == 0 && p.listens == 0 && p.selects == 0, "bluetooth option off does not query, listen or route audio");

        p = new Platform(); p.current = new BluetoothStartup.Route[] { PHONE };
        b = make(p, owned, log); b.capture(true); p.change(DEX); b.ready(0);
        check(p.selects == 0 && p.unlistens == 1, "idle connected headset is not mistaken for the selected output");

        p = new Platform(); b = make(p, owned, log); b.capture(true); p.change(DEX); b.tick(0);
        check(p.selects == 0, "route event before owned display cannot switch audio");
        b.ready(10);
        check(p.selects == 1 && p.unlistens == 1, "creation restores bluetooth once and unregisters the listener");
        check(p.selectedType == BT.internalType && BT.address.equals(p.selectedAddress), "restoration addresses the exact pre-DeX output");
        p.change(PHONE); b.tick(20); b.ready(30);
        check(p.selects == 1, "later manual routes cannot reapply startup restoration");

        p = new Platform(); b = make(p, owned, log); b.capture(true); b.ready(0);
        int reads = p.reads;
        for (int i = 1; i < 40; i++) b.tick(i * 100);
        check(p.reads == reads && p.selects == 0, "unchanged startup does not poll the audio service");
        p.change(DEX); b.tick(3999);
        check(p.selects == 1, "delayed Samsung route event inside the window is handled");

        p = new Platform(); b = make(p, owned, log); b.capture(true); b.ready(0); b.tick(4000); p.change(DEX); b.tick(4001);
        check(p.selects == 0 && p.unlistens == 1, "startup monitoring expires after four seconds");

        p = new Platform(); b = make(p, owned, log); b.capture(true); p.change(PHONE); b.ready(0); p.change(DEX); b.tick(10);
        check(p.selects == 0, "intervening non-DeX choice cancels the correction");

        p = new Platform(); b = make(p, owned, log); b.capture(true); p.change(OTHER); b.ready(0);
        check(p.selects == 0, "different selected bluetooth device is left untouched");

        p = new Platform(); b = make(p, owned, log); b.capture(true); p.outputs = new BluetoothStartup.Route[] { PHONE }; p.change(DEX); b.ready(0);
        check(p.selects == 0, "disconnected original headset is never selected");

        p = new Platform(); p.current = new BluetoothStartup.Route[] { BT, OTHER };
        b = make(p, owned, log); b.capture(true); p.change(DEX); b.ready(0);
        check(p.selects == 0, "multiple selected routes fail closed");

        p = new Platform(); p.outputs = new BluetoothStartup.Route[] { BT, BT };
        b = make(p, owned, log); b.capture(true); p.change(DEX); b.ready(0);
        check(p.selects == 0, "ambiguous duplicate output identities fail closed");

        p = new Platform(); p.current = new BluetoothStartup.Route[] { new BluetoothStartup.Route(8, 128, "") }; p.outputs = p.current;
        b = make(p, owned, log); b.capture(true); p.change(DEX); b.ready(0);
        check(p.selects == 0, "bluetooth output without a stable address is never guessed");

        p = new Platform(); p.current = new BluetoothStartup.Route[] { new BluetoothStartup.Route(8, 0, "invalid") }; p.outputs = p.current;
        b = make(p, owned, log); b.capture(true); p.change(DEX); b.ready(0);
        check(p.selects == 0, "invalid internal output type cannot reach the route setter");

        p = new Platform(); b = make(p, owned, log); b.capture(true); p.change(new BluetoothStartup.Route(25, 32768, "foreign")); b.ready(0);
        check(p.selects == 0, "foreign remote-submix address cannot be changed");

        p = new Platform(); b = make(p, owned, log); b.capture(true); p.change(DEX); owned.set(false); b.ready(0); owned.set(true);
        check(p.selects == 0, "lost display ownership blocks restoration");

        p = new Platform(); b = make(p, owned, log); b.capture(true); p.change(DEX);
        final Platform race = p;
        p.triggerRead = 3;
        p.beforeRead = new Runnable() { @Override public void run() { race.change(PHONE); } };
        b.ready(0);
        check(p.selects == 0, "newer manual route between validation and selection is preserved");

        p = new Platform(); p.failListener = true; b = make(p, owned, log); b.capture(true); b.ready(0);
        check(p.selects == 0 && p.unlistens == 1, "unsupported callbacks fail closed and release partial registration");
        check(log.lines.contains("WARN bluetooth_unavailable"), "unavailable audio API is reported as a fixed warning");

        p = new Platform(); p.failSelect = true; b = make(p, owned, log); b.capture(true); p.change(DEX); b.ready(0); b.tick(20);
        check(p.selects == 1 && p.unlistens == 1, "lost setter reply never causes repeated switches");

        p = new Platform(); p.result = -1; b = make(p, owned, log); b.capture(true); p.change(DEX); b.ready(0); b.tick(20);
        check(p.selects == 1 && log.lines.contains("INFO bluetooth_restore_rejected"), "rejected restoration is reported and not retried");

        p = new Platform(); b = make(p, owned, log); b.capture(true); b.close(); p.change(DEX); b.ready(0);
        check(p.selects == 0 && p.unlistens == 1, "explicit shutdown unregisters without changing audio");

        int[][] families = { {7, 16}, {23, 134217728}, {26, 536870912}, {27, 536870913}, {30, 536870914}, {33, 536870916}, {34, 536870920} };
        for (int[] spec : families) {
            p = new Platform();
            BluetoothStartup.Route route = new BluetoothStartup.Route(spec[0], spec[1], "test-le");
            p.current = new BluetoothStartup.Route[] { route }; p.outputs = p.current;
            Log local = new Log();
            b = make(p, owned, local); b.capture(true); b.close();
            check(local.lines.contains("INFO bluetooth_captured"), "selected bluetooth family can be captured: " + spec[0]);
        }

        boolean addressFree = true;
        for (String line : log.lines) {
            if (line.contains(BT.address) || line.contains(OTHER.address) || !line.matches("(INFO|WARN) bluetooth_[a-z_]+")) addressFree = false;
        }
        check(addressFree, "reports carry only fixed reason tokens, never device addresses");
        return passed;
    }
}
