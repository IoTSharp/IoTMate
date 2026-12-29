"""Collect the public POSE-DB-01 catalogue and private generation references.

Original image bytes stay in the chosen output directory, never in the source tree.
Every run is bounded by item count, request size, request time and wall-clock time.
"""
import argparse
import concurrent.futures
import hashlib
import html
import json
import pathlib
import re
import struct
import sys
import threading
import time
import urllib.error
import urllib.request
import zlib
import requests
from collections import Counter
from datetime import datetime, timezone

BASE = 'https://ai-pose-gallery.pages.dev/'
MAX_ITEMS = 2000
MAX_BYTES = 8 * 1024 * 1024
stop = threading.Event()
local = threading.local()
sessions = []
session_lock = threading.Lock()


def write_json(path, value):
    temporary = path.with_suffix(path.suffix + '.tmp')
    temporary.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    temporary.replace(path)


def fetch(url, deadline):
    if not hasattr(local, 'session'):
        local.session = requests.Session()
        local.session.trust_env = False
        with session_lock:
            sessions.append(local.session)
    for attempt, proxy in enumerate(({}, {'https': 'http://127.0.0.1:7890'})):
        if stop.is_set() or time.monotonic() >= deadline:
            raise TimeoutError('Collection deadline/cancellation')
        try:
            with local.session.get(url, headers={'User-Agent': 'Tibo-Pose-Reference-Importer/1.0'},
                                   proxies=proxy, timeout=(8, 20), stream=True) as response:
                response.raise_for_status()
                if not response.url.startswith(BASE):
                    raise ValueError('Unexpected image redirect')
                data = bytearray()
                for index, chunk in enumerate(response.iter_content(65536)):
                    if index > 128 or len(data) + len(chunk) > MAX_BYTES:
                        raise ValueError('Response exceeds 8 MiB')
                    if stop.is_set() or time.monotonic() >= deadline:
                        raise TimeoutError('Request deadline/cancellation')
                    data.extend(chunk)
                return bytes(data)
        except (requests.RequestException, TimeoutError, OSError):
            if attempt == 1:
                raise
            stop.wait(0.5)
    raise AssertionError('Unreachable')


def validate_png(data):
    if data[:8] != b'\x89PNG\r\n\x1a\n':
        raise ValueError('Invalid PNG signature')
    offset = 8
    dimensions = None
    # At least 12 bytes per chunk, plus a hard cap for untrusted input.
    for _ in range(min(len(data) // 12, 10000)):
        if offset + 12 > len(data):
            break
        length = int.from_bytes(data[offset:offset + 4], 'big')
        end = offset + length + 12
        if end > len(data):
            raise ValueError('Truncated PNG chunk')
        kind = data[offset + 4:offset + 8]
        body = data[offset + 8:end - 4]
        if zlib.crc32(kind + body) != int.from_bytes(data[end - 4:end], 'big'):
            raise ValueError('PNG CRC mismatch')
        if kind == b'IHDR':
            dimensions = struct.unpack('>II', body[:8])
            if not all(0 < size <= 8192 for size in dimensions):
                raise ValueError('PNG dimensions out of bounds')
        if kind == b'IEND':
            if dimensions is None or end != len(data):
                raise ValueError('Invalid PNG ending')
            return dimensions
        offset = end
    raise ValueError('PNG IEND missing')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--output', type=pathlib.Path, required=True)
    parser.add_argument('--limit', type=int, default=MAX_ITEMS)
    parser.add_argument('--seconds', type=int, default=1800)
    parser.add_argument('--workers', type=int, default=4)
    parser.add_argument('--catalog-only', action='store_true')
    args = parser.parse_args()
    if not 0 < args.limit <= MAX_ITEMS or not 0 < args.seconds <= 3600 or not 0 < args.workers <= 4:
        parser.error('Limits: 1..2000 items, 1..3600 seconds, 1..4 workers')
    deadline = time.monotonic() + args.seconds
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    source_path = output / 'source.html'
    if not source_path.exists():
        source_path.write_bytes(fetch(BASE, deadline))
    source = source_path.read_text(encoding='utf-8')
    marker = re.search(r'(?:const|let|var)\s+(?:D|DATA)\s*=\s*', source)
    if marker is None:
        raise ValueError('Public DATA catalogue not found')
    rows, _ = json.JSONDecoder().raw_decode(source[marker.end():])
    if not 0 < len(rows) <= MAX_ITEMS:
        raise ValueError('Catalogue size outside validated bounds')
    seen = set()
    normalized = []
    for row in rows:
        source_id = row['id']
        if not re.fullmatch(r'[A-Za-z0-9_]+', source_id) or source_id in seen:
            raise ValueError('Unsafe/duplicate source ID')
        seen.add(source_id)
        if row['原寸'] != f'img/{source_id}.png' or row['サムネ'] != f'thumbs/{source_id}.jpg':
            raise ValueError('Unexpected image path')
        normalized.append(dict(id='pose-db-01-' + source_id, sourceId=source_id,
            groupId=source_id.rsplit('_', 1)[0], series=row['系統'], number=row['ポーズ番号'],
            category=row['分類'], title=row['ポーズ名'], angle=row['アングル'],
            sourceUrl=BASE, originalUrl=BASE + row['原寸'], previewUrl=BASE + row['サムネ'],
            referenceFile=source_id + '.png'))
    terms_match = re.search(r'id="ipanel1".*?<ul>(.*?)</ul>', source, re.S)
    if not terms_match:
        raise ValueError('Source usage notice missing')
    terms = [html.unescape(re.sub('<[^>]+>', '', value)) for value in re.findall(r'<li>(.*?)</li>', terms_match[1], re.S)]
    catalogue = dict(sourceUrl=BASE, capturedAt=datetime.now(timezone.utc).isoformat(),
        sourceSha256=hashlib.sha256(source_path.read_bytes()).hexdigest(), terms=terms,
        poseCount=len({row['groupId'] for row in normalized}), variantCount=len(normalized), items=normalized)
    write_json(output / 'catalog.json', catalogue)
    titles = json.loads(pathlib.Path(__file__).with_name('titles.zh-CN.json').read_text(encoding='utf-8'))
    if set(titles) != {row['groupId'] for row in normalized}:
        raise ValueError('Chinese action labels do not cover the current catalogue exactly')
    write_json(output / 'titles.zh-CN.json', titles)
    print(json.dumps({key: catalogue[key] for key in ('poseCount', 'variantCount', 'sourceSha256')}) , flush=True)
    print(json.dumps({'series': dict(Counter(row['series'] for row in normalized)), 'categories': dict(Counter(row['category'] for row in normalized))}, ensure_ascii=False), flush=True)
    if args.catalog_only:
        return
    references = output / 'references'
    references.mkdir(exist_ok=True)
    receipt_path = output / 'downloads.json'
    previous = json.loads(receipt_path.read_text(encoding='utf-8')) if receipt_path.exists() else {}
    receipts = dict(previous.get('items', {}))
    failures = []

    def collect(row):
        if stop.is_set() or time.monotonic() >= deadline:
            raise TimeoutError('Collection deadline/cancellation')
        path = references / row['referenceFile']
        if path.exists():
            data = path.read_bytes()
            cached = True
        else:
            data = fetch(row['originalUrl'], deadline)
            cached = False
        width, height = validate_png(data)
        digest = hashlib.sha256(data).hexdigest()
        old = receipts.get(row['sourceId'])
        if old and old['sha256'] != digest:
            raise ValueError('Existing reference changed; retain old receipt')
        if not cached:
            temporary = path.with_suffix('.part')
            try:
                temporary.write_bytes(data)
                temporary.replace(path)
            finally:
                temporary.unlink(missing_ok=True)
        return row['sourceId'], dict(sha256=digest, size=len(data), width=width, height=height, sourceUrl=row['originalUrl'])

    selected = normalized[:args.limit]
    try:
        with concurrent.futures.ThreadPoolExecutor(max_workers=args.workers) as executor:
            jobs = {executor.submit(collect, row): row['sourceId'] for row in selected}
            for index, future in enumerate(concurrent.futures.as_completed(jobs, timeout=args.seconds), 1):
                try:
                    key, value = future.result()
                    receipts[key] = value
                except Exception as error:
                    failures.append({'id': jobs[future], 'error': str(error)})
                if index % 20 == 0 or index == len(selected):
                    write_json(receipt_path, dict(items=receipts, failures=failures, complete=len(receipts) == len(normalized)))
                    print(json.dumps({'completed': index, 'requested': len(selected), 'verified': len(receipts), 'failures': len(failures)}), flush=True)
                if time.monotonic() >= deadline:
                    stop.set()
                    for pending in jobs:
                        pending.cancel()
                    break
    except (KeyboardInterrupt, TimeoutError):
        stop.set()
        raise
    finally:
        for session in sessions:
            session.close()
        write_json(receipt_path, dict(items=receipts, failures=failures, complete=len(receipts) == len(normalized)))
    if failures or len(receipts) < len(selected):
        raise RuntimeError('Incomplete collection; see downloads.json')


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    main()
