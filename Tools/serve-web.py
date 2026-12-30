"""Serves the web build of REWIND, and nothing else, so a phone on the same network can play it.

    python Tools/serve-web.py [address] [port]
"""
import functools
import http.server
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent / "Builds" / "Web"
TYPES = {".js": "application/javascript", ".wasm": "application/wasm", ".data": "application/octet-stream", ".html": "text/html"}


class Handler(http.server.SimpleHTTPRequestHandler):
    def guess_type(self, path):
        path = pathlib.PurePath(path)
        suffix = pathlib.PurePath(path.stem).suffix if path.suffix == ".gz" else path.suffix
        return TYPES.get(suffix, super().guess_type(str(path)))

    def end_headers(self):
        if self.path.split("?")[0].endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()

    def list_directory(self, path):
        self.send_error(404)


if __name__ == "__main__":
    address = sys.argv[1] if len(sys.argv) > 1 else "127.0.0.1"
    port = int(sys.argv[2]) if len(sys.argv) > 2 else 8080
    server = http.server.ThreadingHTTPServer((address, port), functools.partial(Handler, directory=str(ROOT)))
    print(f"REWIND is at http://{address}:{port}", flush=True)
    server.serve_forever()
