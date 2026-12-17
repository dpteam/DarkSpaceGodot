#!/usr/bin/env python3
"""Download only the Windows x86_64 Godot export templates from a .tpz over HTTP Range.

The full Godot .NET export templates archive is ~1.2 GB (all platforms); the
Windows x86_64 release template (plus console wrapper and version.txt) is only
~40 MB compressed. This helper reads the remote ZIP central directory via HTTP
Range requests, downloads just the needed entries in parallel chunks and writes
them into the standard Godot export_templates folder.

Stdlib only (Python 3.10+). No external dependencies.
"""
from __future__ import annotations

import argparse
import concurrent.futures
import io
import os
import struct
import sys
import time
import urllib.error
import urllib.request
import zipfile
import zlib

DEFAULT_URL = (
    "https://github.com/godotengine/godot/releases/download/"
    "{version}-stable/Godot_v{version}-stable_mono_export_templates.tpz"
)
USER_AGENT = "DarkSpace-template-fetcher/1.0"


class HttpRangeFile(io.RawIOBase):
    def __init__(self, url: str, timeout: float = 60.0) -> None:
        self.timeout = timeout
        req = urllib.request.Request(url, method="HEAD", headers={"User-Agent": USER_AGENT})
        with urllib.request.urlopen(req, timeout=timeout) as r:
            self.length = int(r.headers["Content-Length"])
            self.url = r.geturl()
        self.pos = 0

    def readable(self) -> bool:
        return True

    def seekable(self) -> bool:
        return True

    def tell(self) -> int:
        return self.pos

    def seek(self, offset: int, whence: int = io.SEEK_SET) -> int:
        if whence == io.SEEK_SET:
            self.pos = offset
        elif whence == io.SEEK_CUR:
            self.pos += offset
        elif whence == io.SEEK_END:
            self.pos = self.length + offset
        else:
            raise ValueError(f"invalid whence: {whence}")
        self.pos = max(0, min(self.length, self.pos))
        return self.pos

    def readinto(self, b) -> int:
        data = self.read(len(b))
        n = len(data)
        b[:n] = data
        return n

    def read(self, n: int = -1) -> bytes:
        if n == 0 or self.pos >= self.length:
            return b""
        if n < 0 or self.pos + n > self.length:
            n = self.length - self.pos
        data = fetch_range(self.url, self.pos, self.pos + n - 1, self.timeout)
        self.pos += len(data)
        return data


def fetch_range(url: str, start: int, end: int, timeout: float = 120.0, retries: int = 4) -> bytes:
    last_err: Exception | None = None
    for attempt in range(retries):
        try:
            req = urllib.request.Request(
                url,
                headers={"Range": f"bytes={start}-{end}", "User-Agent": USER_AGENT},
            )
            with urllib.request.urlopen(req, timeout=timeout) as r:
                data = r.read()
            if len(data) != end - start + 1:
                raise IOError(f"short read: got {len(data)} bytes, expected {end - start + 1}")
            return data
        except Exception as exc:  # noqa: BLE001 - retry any network error
            last_err = exc
            if attempt < retries - 1:
                time.sleep(1.0 + attempt)
    raise IOError(f"range {start}-{end} failed: {last_err}")


def fetch_compressed(url: str, start: int, size: int, workers: int = 8, chunk_size: int = 2 * 1024 * 1024) -> bytes:
    if size <= 0:
        return b""
    ranges = []
    pos = 0
    while pos < size:
        chunk = min(chunk_size, size - pos)
        ranges.append((start + pos, start + pos + chunk - 1))
        pos += chunk
    if len(ranges) == 1:
        return fetch_range(url, ranges[0][0], ranges[0][1])
    parts: list[bytes | None] = [None] * len(ranges)
    with concurrent.futures.ThreadPoolExecutor(max_workers=workers) as pool:
        futures = {pool.submit(fetch_range, url, s, e): i for i, (s, e) in enumerate(ranges)}
        done = 0
        total = sum(e - s + 1 for s, e in ranges)
        received = 0
        for fut in concurrent.futures.as_completed(futures):
            idx = futures[fut]
            data = fut.result()
            parts[idx] = data
            done += 1
            received += len(data)
            if done == len(ranges) or done % 4 == 0:
                print(f"    {received / 1048576:.1f}/{total / 1048576:.1f} MB", flush=True)
    return b"".join(p for p in parts if p is not None)


def extract_entry(url: str, reader: HttpRangeFile, info: zipfile.ZipInfo, dest: str) -> None:
    reader.seek(info.header_offset)
    header = reader.read(30)
    if len(header) != 30:
        raise IOError(f"cannot read local header for {info.filename}")
    sig, _ver, _flags, _method, _mtime, _mdate, _crc, _csize, _usize, nlen, elen = struct.unpack(
        "<IHHHHHIIIHH", header
    )
    if sig != 0x04034B50:
        raise IOError(f"bad local header signature for {info.filename}")
    data_start = info.header_offset + 30 + nlen + elen
    print(f"  {info.filename} ({info.compress_size / 1048576:.1f} MB compressed)", flush=True)
    compressed = fetch_compressed(url, data_start, info.compress_size)
    if info.compress_type == zipfile.ZIP_STORED:
        data = compressed
    elif info.compress_type == zipfile.ZIP_DEFLATED:
        decomp = zlib.decompressobj(-15)
        data = decomp.decompress(compressed) + decomp.flush()
    else:
        raise IOError(f"unsupported compression type {info.compress_type} for {info.filename}")
    if len(data) != info.file_size:
        raise IOError(f"size mismatch for {info.filename}: {len(data)} != {info.file_size}")
    crc = zlib.crc32(data) & 0xFFFFFFFF
    if crc != info.CRC:
        raise IOError(f"CRC mismatch for {info.filename}")
    rel = info.filename
    if rel.startswith("templates/"):
        rel = rel[len("templates/") :]
    out_path = os.path.join(dest, rel)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    with open(out_path, "wb") as f:
        f.write(data)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--version", default="4.7.1")
    ap.add_argument("--url", default="")
    ap.add_argument("--dest", required=True, help="Godot export template folder (e.g. .../4.7.1.stable.mono)")
    ap.add_argument("--include-debug", action="store_true", help="also fetch debug x86_64 templates")
    ap.add_argument("--all-windows", action="store_true", help="fetch all windows templates (x86_32/arm64 too)")
    args = ap.parse_args()

    url = args.url or DEFAULT_URL.format(version=args.version)
    print(f"[templates] remote: {url}", flush=True)
    reader = HttpRangeFile(url)
    print(f"[templates] archive size: {reader.length / 1048576:.1f} MB", flush=True)
    with zipfile.ZipFile(reader) as zf:
        names = []
        if args.all_windows:
            match = lambda n: n.startswith("templates/windows_")
        else:
            wanted = ["windows_release_x86_64.exe", "windows_release_x86_64_console.exe"]
            if args.include_debug:
                wanted += ["windows_debug_x86_64.exe", "windows_debug_x86_64_console.exe"]
            exact = {f"templates/{w}" for w in wanted}
            match = lambda n: n in exact
        for info in zf.infolist():
            if info.filename == "templates/version.txt" or match(info.filename):
                names.append(info)
        if not names:
            print("[templates] ERROR: no matching template entries in archive", file=sys.stderr)
            return 1
        os.makedirs(args.dest, exist_ok=True)
        total = sum(i.compress_size for i in names)
        print(
            f"[templates] fetching {len(names)} entries (~{total / 1048576:.1f} MB compressed) into {args.dest}",
            flush=True,
        )
        for info in names:
            extract_entry(reader.url, reader, info, args.dest)
    print("[templates] done", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
