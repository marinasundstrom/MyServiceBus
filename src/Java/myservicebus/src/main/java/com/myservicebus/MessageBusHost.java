package com.myservicebus;

import java.util.ArrayList;
import java.util.Collection;
import java.util.List;

/** Owns startup and shutdown of the buses registered with an application. */
public final class MessageBusHost implements AutoCloseable {
    private final List<MessageBus> buses;
    private final List<MessageBus> started = new ArrayList<>();

    MessageBusHost(Collection<? extends MessageBus> buses) {
        this.buses = List.copyOf(buses);
    }

    /** Starts each bus in registration order. Rolls back completed starts on failure. */
    public synchronized void start() throws Exception {
        try {
            for (var bus : buses) {
                if (!started.contains(bus)) {
                    bus.start();
                    started.add(bus);
                }
            }
        } catch (Exception failure) {
            try {
                close();
            } catch (Exception stopFailure) {
                failure.addSuppressed(stopFailure);
            }
            throw failure;
        }
    }

    @Override
    public synchronized void close() throws Exception {
        Exception failure = null;
        for (int i = started.size() - 1; i >= 0; i--) {
            try {
                started.get(i).stop();
                started.remove(i);
            } catch (Exception ex) {
                if (failure == null)
                    failure = ex;
                else
                    failure.addSuppressed(ex);
            }
        }
        if (failure != null)
            throw failure;
    }
}
