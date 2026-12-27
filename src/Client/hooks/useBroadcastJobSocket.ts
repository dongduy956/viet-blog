"use client";

import { useEffect, useRef } from "react";
import { tokenStorage } from "@/libs/api";
import {
  broadcastJobSocketUrl,
  type BroadcastJobSocketMessage,
} from "@/services/broadcastService";

export function useBroadcastJobSocket(
  jobIds: readonly string[],
  onMessage: (message: BroadcastJobSocketMessage) => void,
) {
  const onMessageRef = useRef(onMessage);
  const watchKey = [...new Set(jobIds.filter(Boolean))].sort().join(",");

  useEffect(() => {
    onMessageRef.current = onMessage;
  }, [onMessage]);

  useEffect(() => {
    if (!watchKey) return;

    const watchedJobIds = watchKey.split(",");
    const latestUpdates = new Map<string, number>();
    let stopped = false;
    let socket: WebSocket | null = null;
    let socketReady = false;
    let reconnectTimer: number | undefined;
    let reconnectDelay = 1_000;

    const sendWatch = () => {
      if (!socketReady || socket?.readyState !== WebSocket.OPEN) return;
      socket.send(JSON.stringify({ type: "watch", jobIds: watchedJobIds }));
    };

    const scheduleReconnect = () => {
      if (stopped) return;
      reconnectTimer = window.setTimeout(connect, reconnectDelay);
      reconnectDelay = Math.min(reconnectDelay * 2, 30_000);
    };

    const connect = () => {
      const accessToken = tokenStorage.getAccessToken();
      if (stopped || !accessToken || socket?.readyState === WebSocket.CONNECTING ||
          socket?.readyState === WebSocket.OPEN) return;

      socketReady = false;
      const currentSocket = new WebSocket(broadcastJobSocketUrl());
      socket = currentSocket;
      currentSocket.onopen = () => {
        reconnectDelay = 1_000;
        currentSocket.send(JSON.stringify({ type: "authenticate", accessToken }));
      };
      currentSocket.onmessage = (event) => {
        try {
          const message = JSON.parse(String(event.data)) as BroadcastJobSocketMessage;
          if (message.type === "ready") {
            socketReady = true;
            sendWatch();
            return;
          }
          if (message.type === "broadcast-job-changed" && message.jobId && message.updatedAt) {
            const updatedAt = Date.parse(message.updatedAt);
            const latest = latestUpdates.get(message.jobId);
            if (!Number.isNaN(updatedAt) && latest != null && updatedAt < latest) return;
            if (!Number.isNaN(updatedAt)) latestUpdates.set(message.jobId, updatedAt);
          }
          onMessageRef.current(message);
        } catch {
          // Keep the connection alive when a malformed message is received.
        }
      };
      currentSocket.onerror = () => currentSocket.close();
      currentSocket.onclose = () => {
        if (socket === currentSocket) socket = null;
        socketReady = false;
        scheduleReconnect();
      };
    };

    const handleOnline = () => {
      if (socketReady) sendWatch();
      else {
        if (reconnectTimer !== undefined) window.clearTimeout(reconnectTimer);
        reconnectTimer = undefined;
        connect();
      }
    };

    window.addEventListener("online", handleOnline);
    connect();

    return () => {
      stopped = true;
      window.removeEventListener("online", handleOnline);
      if (reconnectTimer !== undefined) window.clearTimeout(reconnectTimer);
      socket?.close();
    };
  }, [watchKey]);
}
