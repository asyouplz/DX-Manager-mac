// SPDX-License-Identifier: Apache-2.0
package com.dxmanager.loopback;

import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;
import java.util.List;
import java.util.concurrent.Executor;

/**
 * Reflection-only Samsung audio access for {@link BluetoothStartup}. No SDK jar,
 * no settings writes. Ported from the upstream DX Manager v3 NativeAudioRouter.
 */
final class SamsungAudio implements BluetoothStartup.Platform {
    private static final int GET_DEVICES_OUTPUTS = 2;
    private static final int USAGE_MEDIA = 1;
    private static final int CONTENT_TYPE_MUSIC = 2;
    private Object service;
    private Object attributes;
    private Method selectByUser;
    private Method devicesStatic;
    private Method devicesForAttributes;
    private Object manager;
    private Object listener;
    private Method removeListener;

    private synchronized void prepare() throws Exception {
        if (service != null) return;
        Class<?> binderClass = Class.forName("android.os.IBinder");
        Object binder = Class.forName("android.os.ServiceManager")
                .getMethod("getService", String.class).invoke(null, "audio");
        Object audio = Class.forName("android.media.IAudioService$Stub")
                .getMethod("asInterface", binderClass).invoke(null, binder);
        if (audio == null) throw new IllegalStateException("audio service unavailable");
        Class<?> api = Class.forName("android.media.IAudioService");
        Class<?> attributesClass = Class.forName("android.media.AudioAttributes");
        selectByUser = api.getMethod("setDeviceToForceByUser", int.class, String.class, boolean.class);
        devicesForAttributes = api.getMethod("getDevicesForAttributes", attributesClass);
        devicesStatic = Class.forName("android.media.AudioManager").getDeclaredMethod("getDevicesStatic", int.class);
        devicesStatic.setAccessible(true);
        Class<?> builderClass = Class.forName("android.media.AudioAttributes$Builder");
        Object builder = builderClass.getConstructor().newInstance();
        builderClass.getMethod("setUsage", int.class).invoke(builder, Integer.valueOf(USAGE_MEDIA));
        builderClass.getMethod("setContentType", int.class).invoke(builder, Integer.valueOf(CONTENT_TYPE_MUSIC));
        attributes = builderClass.getMethod("build").invoke(builder);
        service = audio;
    }

    @Override public synchronized BluetoothStartup.Route[] routes() throws Exception {
        prepare();
        Object raw = devicesForAttributes.invoke(service, attributes);
        if (!(raw instanceof List)) throw new IllegalStateException("media route list unavailable");
        List<?> values = (List<?>) raw;
        Class<?> api = Class.forName("android.media.AudioDeviceAttributes");
        Method type = api.getMethod("getType");
        Method internal = api.getMethod("getInternalType");
        Method address = api.getMethod("getAddress");
        BluetoothStartup.Route[] result = new BluetoothStartup.Route[values.size()];
        for (int n = 0; n < result.length; n++) {
            Object value = values.get(n);
            result[n] = new BluetoothStartup.Route(((Integer) type.invoke(value)).intValue(),
                    ((Integer) internal.invoke(value)).intValue(), (String) address.invoke(value));
        }
        return result;
    }

    @Override public synchronized BluetoothStartup.Route[] connected() throws Exception {
        prepare();
        Object[] values = (Object[]) devicesStatic.invoke(null, Integer.valueOf(GET_DEVICES_OUTPUTS));
        if (values == null) throw new IllegalStateException("output list unavailable");
        Class<?> api = Class.forName("android.media.AudioDeviceInfo");
        Method type = api.getMethod("getType");
        Method internal = api.getMethod("getInternalType");
        Method address = api.getMethod("getAddress");
        BluetoothStartup.Route[] result = new BluetoothStartup.Route[values.length];
        for (int n = 0; n < result.length; n++) {
            result[n] = new BluetoothStartup.Route(((Integer) type.invoke(values[n])).intValue(),
                    ((Integer) internal.invoke(values[n])).intValue(), (String) address.invoke(values[n]));
        }
        return result;
    }

    @Override public synchronized void listen(final Runnable changed) throws Exception {
        prepare();
        Class<?> api = Class.forName("android.media.AudioManager");
        java.lang.reflect.Constructor<?> constructor = api.getDeclaredConstructor();
        constructor.setAccessible(true);
        Object audioManager = constructor.newInstance();
        Class<?> callback = Class.forName("android.media.AudioManager$OnDevicesForAttributesChangedListener");
        Object proxy = Proxy.newProxyInstance(callback.getClassLoader(), new Class<?>[] { callback },
                new InvocationHandler() {
                    @Override public Object invoke(Object self, Method method, Object[] args) {
                        String name = method.getName();
                        if (name.equals("hashCode")) return Integer.valueOf(System.identityHashCode(self));
                        if (name.equals("equals")) return Boolean.valueOf(args != null && self == args[0]);
                        if (name.equals("toString")) return "DXM loopback Bluetooth startup listener";
                        if (name.equals("onDevicesForAttributesChanged")) changed.run();
                        return null;
                    }
                });
        Executor direct = new Executor() {
            @Override public void execute(Runnable task) { task.run(); }
        };
        Method remove = api.getMethod("removeOnDevicesForAttributesChangedListener", callback);
        api.getMethod("addOnDevicesForAttributesChangedListener",
                Class.forName("android.media.AudioAttributes"), Executor.class, callback)
                .invoke(audioManager, attributes, direct, proxy);
        manager = audioManager;
        listener = proxy;
        removeListener = remove;
    }

    @Override public synchronized void unlisten() throws Exception {
        if (manager == null || listener == null || removeListener == null) return;
        try { removeListener.invoke(manager, listener); }
        finally { listener = null; manager = null; }
    }

    @Override public synchronized int select(int internalType, String address) throws Exception {
        prepare();
        return ((Integer) selectByUser.invoke(service, Integer.valueOf(internalType), address, Boolean.FALSE)).intValue();
    }
}
