"""Opens the lag spike for a person to play, with simulated lag and bots as the other players.

Usage: python play.py [round-trip ms, default 100] [bots, default 3] [SSH host name or address, default aot-server]
"""
import subprocess
import sys

sys.dont_write_bytecode = True  # Unity would import the cache folder.

from measure import GAME, OUT, Proxy

PORT = 7979
LOCAL = 8200


def resolve(host):
    """Looks the address up in the local SSH settings, so it stays out of this public repository."""
    settings = subprocess.run(["ssh", "-G", host], capture_output=True, text=True, check=True).stdout
    return next(line.split()[1] for line in settings.splitlines() if line.startswith("hostname "))


def main():
    delay = int(sys.argv[1]) if len(sys.argv) > 1 else 100
    bots = int(sys.argv[2]) if len(sys.argv) > 2 else 3
    address = resolve(sys.argv[3] if len(sys.argv) > 3 else "aot-server")
    OUT.mkdir(parents=True, exist_ok=True)
    proxy = Proxy(LOCAL, PORT, delay, address)
    proxy.start()
    common = ["-spikeRole", "client", "-spikePort", str(LOCAL), "-spikeSeconds", "0"]
    others = [subprocess.Popen([str(GAME), "-batchmode", "-nographics", "-logFile", str(OUT / f"bot{i}.log"), *common])
              for i in range(bots)]
    try:
        subprocess.run([str(GAME), "-logFile", str(OUT / "human.log"), "-screen-fullscreen", "0",
                        "-screen-width", "1600", "-screen-height", "900", *common])
    finally:
        for bot in others:
            bot.kill()


main()
