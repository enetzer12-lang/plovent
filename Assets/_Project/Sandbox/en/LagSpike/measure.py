"""Runs the lag spike: one server, several clients, simulated delay and loss, real UDP traffic.

Usage: python measure.py <players>x<round-trip ms>[@port] ...   (all named runs happen at the same time)
"""
import heapq
import itertools
import json
import os
import random
import select
import socket
import subprocess
import sys
import threading
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[5]
GAME = ROOT / "Builds" / "LagSpike" / "Windows" / "LagSpike.exe"
OUT = ROOT / ".dev" / "lag-spike"
SECONDS = int(os.environ.get("SPIKE_SECONDS", 20))
LIMIT = SECONDS + 25
JITTER = 0.005
LOSS = float(os.environ.get("SPIKE_LOSS", 0.02))
# An SSH host name runs the server there instead of here. It needs the server build in REMOTE_HOME.
REMOTE = os.environ.get("SPIKE_REMOTE", "")
REMOTE_ADDRESS = os.environ.get("SPIKE_REMOTE_ADDRESS", "")
REMOTE_HOME = "/opt/aot-spike"
SSH = ["ssh", "-o", "BatchMode=yes", "-o", "ClearAllForwardings=yes", REMOTE]
REORDER = "SPIKE_REORDER" in os.environ


class Proxy(threading.Thread):
    """Forwards packets with delay, jitter and loss, and counts them. 28 bytes per packet are the IP and UDP headers."""

    def __init__(self, port, server_port, round_trip, address=REMOTE_ADDRESS):
        super().__init__(daemon=True)
        self.front = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.front.bind(("127.0.0.1", port))
        self.server = (address or "127.0.0.1", server_port)
        self.backs, self.owners = {}, {}
        self.up = self.down = 0
        self.first = self.last = None
        self.running = True
        self.delay = round_trip / 2000
        self.queue, self.order, self.lock = [], itertools.count(), threading.Lock()
        self.lost = self.total = 0
        self.counts, self.errors, self.latest = {}, [], {}

    def send(self, sock, data, target):
        self.total += 1
        if not self.delay:
            sock.sendto(data, target)
        elif random.random() < LOSS:
            self.lost += 1
        else:
            due = time.perf_counter() + self.delay + random.uniform(-JITTER, JITTER)
            with self.lock:
                if not REORDER:
                    # Jitter on the internet rarely changes the order of packets on one route.
                    due = self.latest[target] = max(due, self.latest.get(target, 0))
                heapq.heappush(self.queue, (due, next(self.order), sock, data, target))

    def deliver(self):
        while self.running:
            time.sleep(0.001)
            while True:
                with self.lock:
                    if not self.queue or self.queue[0][0] > time.perf_counter():
                        break
                    _, _, sock, data, target = heapq.heappop(self.queue)
                sock.sendto(data, target)

    def run(self):
        threading.Thread(target=self.deliver, daemon=True).start()
        while self.running:
            ready, _, _ = select.select([self.front, *self.owners], [], [], 0.2)
            for sock in ready:
                try:
                    data, source = sock.recvfrom(65536)
                except OSError as error:
                    self.errors.append((self.owners.get(sock, "front"), error.errno))
                    continue  # Windows reports a closed peer this way.
                self.last = time.time()
                key = (source[1], "up") if sock is self.front else (self.owners[sock][1], "down")
                self.counts[key] = self.counts.get(key, 0) + 1
                self.first = self.first or self.last
                if sock is self.front:
                    if source not in self.backs:
                        back = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
                        back.bind(("127.0.0.1" if self.server[0] == "127.0.0.1" else "", 0))
                        self.backs[source], self.owners[back] = back, source
                    self.send(self.backs[source], data, self.server)
                    self.up += len(data) + 28
                else:
                    self.send(self.front, data, self.owners[sock])
                    self.down += len(data) + 28


def launch(name, arguments):
    log = OUT / f"{name}.log"
    report = OUT / f"{name}.json"
    report.unlink(missing_ok=True)
    return subprocess.Popen([str(GAME), "-batchmode", "-nographics", "-logFile", str(log), "-spikeReport", str(report),
                             "-spikeSeconds", str(SECONDS), *arguments]), report


def launch_remote(name, port):
    """The server stops by itself; RuntimeMaxSec ends it if nobody ever joins."""
    report = OUT / f"{name}.json"
    report.unlink(missing_ok=True)
    log = open(OUT / f"{name}.log", "w", encoding="utf-8")
    command = (f"systemd-run --quiet --wait --collect --pipe --uid=aot --gid=aot -p RuntimeMaxSec={LIMIT} "
               f"-p WorkingDirectory={REMOTE_HOME}/out {REMOTE_HOME}/game/LagSpike.x86_64 -logFile - -spikeRole server "
               f"-spikePort {port} -spikeSeconds {SECONDS} -spikeReport {REMOTE_HOME}/out/{name}.json")
    return subprocess.Popen([*SSH, command.replace("--quiet ", "")], stdout=log, stderr=subprocess.STDOUT), report


def scenario(text, index):
    players, delay = (int(part) for part in text.split("x"))
    text = f"{text}-{index}"
    port = 8100 + index * 10
    proxy = Proxy(port + 1, port, delay)
    proxy.start()
    server = launch_remote(f"{text}-server", port) if REMOTE else launch(f"{text}-server", ["-spikeRole", "server", "-spikePort", str(port), *os.environ.get("SPIKE_SERVER_ARGS", "").split()])
    time.sleep(3)
    clients = [launch(f"{text}-client{i}", ["-spikeRole", "client", "-spikePort", str(port + 1)])
               for i in range(players)]
    return text, players, proxy, server, clients


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    runs = [scenario(text, index) for index, text in enumerate(sys.argv[1:])]
    processes = [process for _, _, _, server, clients in runs for process, _ in (server, *clients)]
    deadline = time.time() + LIMIT
    while time.time() < deadline and any(process.poll() is None for process in processes):
        time.sleep(0.5)
    late = [process for process in processes if process.poll() is None]
    for process in late:
        process.kill()
    if late:
        print(f"WARN {len(late)} processes did not end in time and were stopped")

    for text, players, proxy, (_, server_report), clients in runs:
        if REMOTE:
            found = subprocess.run([*SSH, f"cat {REMOTE_HOME}/out/{text}-server.json"], capture_output=True, text=True)
            if found.returncode == 0:
                server_report.write_text(found.stdout)
        proxy.running = False
        span = max(1e-3, (proxy.last or 1) - (proxy.first or 0))
        print(f"\n== {text}: per player {proxy.down / span / players / 1024:.1f} KiB/s down, "
              f"{proxy.up / span / players / 1024:.1f} KiB/s up, lost {proxy.lost}/{proxy.total} packets")
        if late or os.environ.get("SPIKE_DEBUG"):
            print(f"  packets {proxy.counts}, socket errors {proxy.errors[:6]} ({len(proxy.errors)}), alive {proxy.is_alive()}")
        for name, path in [("server", server_report), *((f"client{i}", report) for i, (_, report) in enumerate(clients))]:
            if not path.exists():
                print(f"{name}: NO REPORT")
                continue
            r = json.loads(path.read_text())
            line = (f"{name}: frames {r['frames']}, players {r['maxPlayers']}, motor {r['motorMicrosecondsPerStep']:.1f} us/step, "
                    f"{r['motorStepsPerFrame']:.1f} steps/frame")
            line += f", map {r['mapHash']}"
            if name != "server":
                line += (f", rtt {r['meanRtt']:.1f}, reconciles {r['reconciles']}, >1mm {r['over1mm']}, >1cm {r['over1cm']}, "
                         f">10cm {r['over10cm']}, >1m {r['over1m']}, p99 {r['p99Correction']:.4f} m, max {r['maxCorrection']:.3f} m, "
                         f"remote jumps {r['remoteJumps']}/{r['remoteFrames']}, flew {r['localDistance']:.0f} m, "
                         f"top {r['topSpeed']:.0f} m/s, on a line {100 * r['lineFrames'] / max(1, r['frames']):.0f}%, connect attempts {r['connectAttempts']}")
            print(line)


if __name__ == "__main__":
    main()
