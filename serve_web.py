"""Serves Build/Web with the headers a Brotli build needs, and links a phone to the game: python3 serve_web.py [port]

The game opens /pair and gets a four digit code. A phone that opens /pair?code=1234 is then its controller: this server
passes every message on, from the phone to the game and back.
"""
import base64
import hashlib
import http.server
import pathlib
import secrets
import socket
import sys
import threading
import time
import urllib.parse

ROOT = pathlib.Path(__file__).resolve().parent / "Build/Web"
TYPES = {".js": "application/javascript", ".wasm": "application/wasm", ".data": "application/octet-stream"}
LONGEST = 1024
# A phone reports at least once a second. One that goes quiet for this long has locked its screen or left the network.
QUIET = 5
# Wrong codes one address may try in a minute.
TRIES = 10


def lan_address():
    """The address of this computer that a phone on the same Wi-Fi can reach. Nothing is sent."""
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as probe:
        try:
            probe.connect(("10.255.255.255", 1))
            return probe.getsockname()[0]
        except OSError:
            return "127.0.0.1"


class Peer:
    """One end of a WebSocket that carries short text messages."""

    def __init__(self, handler):
        self.source, self.link, self.lock = handler.rfile, handler.connection, threading.Lock()
        self.link.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)

    def frame(self, kind, data):
        size = bytes([len(data)]) if len(data) < 126 else b"\x7e" + len(data).to_bytes(2, "big")
        try:
            with self.lock:
                self.link.sendall(bytes([0x80 | kind]) + size + data)
        except OSError:
            pass  # Its own thread notices that the link is gone.

    def send(self, text):
        self.frame(1, text.encode())

    def messages(self):
        """Every text that arrives, until the other side leaves, goes quiet or breaks the protocol."""
        try:
            while True:
                first, second = self.exactly(2)
                size = second & 0x7f
                if size == 126:
                    size = int.from_bytes(self.exactly(2), "big")
                if size > LONGEST or not second & 0x80:
                    return
                mask, data = self.exactly(4), self.exactly(size)
                data = bytes(byte ^ mask[i % 4] for i, byte in enumerate(data))
                kind = first & 0x0f
                if kind == 1:
                    yield data.decode()
                elif kind == 9:
                    self.frame(10, data)
                elif kind != 10:
                    return
        except (OSError, EOFError, UnicodeDecodeError):
            return

    def exactly(self, count):
        data = self.source.read(count)
        if len(data) < count:
            raise EOFError
        return data

    def close(self):
        self.frame(8, b"")
        try:
            self.link.shutdown(socket.SHUT_RDWR)
        except OSError:
            pass


class Room:
    def __init__(self, game):
        self.game, self.phone = game, None


rooms, misses, guard = {}, {}, threading.Lock()


def host(game):
    """Holds a room open for as long as the game's page is."""
    with guard:
        code = next(c for c in iter(lambda: f"{secrets.randbelow(10000):04}", None) if c not in rooms)
        room = rooms[code] = Room(game)
    game.send(f"code {code} {lan_address()}")
    for text in game.messages():
        if phone := room.phone:
            phone.send(text)
    with guard:
        del rooms[code]
    if room.phone:
        room.phone.close()


def join(phone, code, address):
    with guard:
        now = time.monotonic()
        tried = misses[address] = [t for t in misses.get(address, ()) if now - t < 60]
        room = rooms.get(code) if len(tried) < TRIES else None
        if room:
            last, room.phone = room.phone, phone
        else:
            tried.append(now)
    if not room:
        phone.send("wait" if len(tried) > TRIES else "wrong")
        return
    if last:
        last.send("replaced")
        last.close()
    phone.link.settimeout(QUIET)
    phone.send("in")
    room.game.send("in")
    for text in phone.messages():
        room.game.send(f"pad {text}")
    with guard:
        left = room.phone is phone
        if left:
            room.phone = None
    if left:
        room.game.send("out")


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args):
        super().__init__(*args, directory=ROOT)

    def do_GET(self):
        address = urllib.parse.urlsplit(self.path)
        if address.path == "/pair":
            self.pair(urllib.parse.parse_qs(address.query).get("code"))
        else:
            super().do_GET()

    def pair(self, code):
        key, origin = self.headers.get("Sec-WebSocket-Key"), self.headers.get("Origin", "")
        # Any website the player has open could reach this server; only the game's own pages may talk to it.
        if not key or urllib.parse.urlsplit(origin).netloc != self.headers.get("Host"):
            self.send_error(400)
            return
        accept = base64.b64encode(hashlib.sha1(f"{key}258EAFA5-E914-47DA-95CA-C5AB0DC85B11".encode()).digest()).decode()
        self.wfile.write("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                         f"Sec-WebSocket-Accept: {accept}\r\n\r\n".encode())
        self.close_connection = True
        peer = Peer(self)
        if code:
            join(peer, code[0], self.client_address[0])
        else:
            host(peer)
        peer.close()

    def guess_type(self, path):
        name = path.removesuffix(".unityweb")
        return TYPES.get(pathlib.Path(name).suffix, super().guess_type(name))

    def end_headers(self):
        if self.path.split("?")[0].endswith(".unityweb"):
            self.send_header("Content-Encoding", "br")
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()


if __name__ == "__main__":
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8377
    print(f"Game: http://localhost:{port}\nPhone: http://{lan_address()}:{port}", flush=True)
    http.server.ThreadingHTTPServer(("", port), Handler).serve_forever()
