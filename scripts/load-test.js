import http from "k6/http";
import ws from "k6/ws";
import { check } from "k6";

export const options = {
  vus: Number(__ENV.VUS || 200),
  iterations: Number(__ENV.ITERATIONS || 200),
  thresholds: {
    checks: ["rate>0.95"]
  }
};

const baseUrl = (__ENV.BASE_URL || "https://localhost:7174").replace(/\/$/, "");
const pin = __ENV.PIN;
const optionId = Number(__ENV.OPTION_ID || 0);

export default function () {
  if (!pin) throw new Error("Set PIN to an active game PIN before running the load test.");
  const negotiate = http.post(`${baseUrl}/hubs/game/negotiate?negotiateVersion=1`, null);
  check(negotiate, { "SignalR negotiate succeeds": response => response.status === 200 });
  const token = negotiate.json("connectionToken");
  const socketUrl = `${baseUrl.replace(/^http/, "ws")}/hubs/game?id=${encodeURIComponent(token)}`;

  const result = ws.connect(socketUrl, {}, socket => {
    socket.on("open", () => {
      socket.send('{"protocol":"json","version":1}\u001e');
      socket.setTimeout(() => {
        socket.send(JSON.stringify({
          type: 1,
          invocationId: "join",
          target: "JoinGame",
          arguments: [pin, `load-${__VU}-${__ITER}`, null]
        }) + "\u001e");
      }, 100);
      if (optionId) {
        socket.setTimeout(() => {
          socket.send(JSON.stringify({
            type: 1,
            invocationId: "answer",
            target: "SubmitAnswer",
            arguments: [pin, optionId]
          }) + "\u001e");
        }, 1200);
      }
      socket.setTimeout(() => socket.close(), 3000);
    });
  });
  check(result, { "WebSocket upgrade succeeds": response => response?.status === 101 });
}
