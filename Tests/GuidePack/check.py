"""Check portable guide dependencies, read-only, from a Flight or Unity extraction root."""
import argparse
import hashlib
import json
import os
import re
import stat
import subprocess
import tempfile
from html import unescape
from pathlib import Path
from urllib.parse import unquote

from card import Card

README = 'README.md'
FIRST = 'Docs/First-voyage.html'
# Identity and minimum embedded asset inventory. A valid but swapped card is still wrong.
CARDS = {
    FIRST: ('First voyage', 31, 3),
    'Docs/Shipyard.html': ('Shipyard', 8, 0),
    'Docs/Stations.html': ('Battle stations', 0, 0),
    'Docs/Damage-control.html': ('Damage control', 29, 0),
    'Docs/Fire-control.html': ('Wind & shot', 0, 0),
    'Docs/Private-match.html': ('Private match', 0, 0),
    'Docs/Handbook.html': ('Captain’s handbook', 1, 0),
}
GUIDES = (*CARDS, 'Docs/Field-guide.md', 'Docs/Notices.txt')
REQUIRED = (README, *GUIDES)


def exact(root, name):
    """Never let Windows correct case or resolve a junction on our behalf."""
    path = root
    for part in name.split('/'):
        names = [p.name for p in path.iterdir() if p.name.casefold() == part.casefold()]
        if not names:
            raise ValueError(f'missing {name}')
        if names != [part]:
            raise ValueError(f'case mismatch/collision for {name}: {names}')
        path /= part
        info = path.lstat()
        if stat.S_ISLNK(info.st_mode) or getattr(info, 'st_file_attributes', 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise ValueError(f'redirected path: {name}')
    if not stat.S_ISREG(info.st_mode) or not info.st_size:
        raise ValueError(f'empty or not a file: {name}')
    return path


# Other shipped files linked from the root; only inspect these named files, not the game tree.
CREDITS = ('Art/Observatory/inputs.json', 'Art/Observatory/citations.json')
COMPANIONS = ('Docs/Architecture.md', *CREDITS)
EXITS = {
    FIRST: ('Field-guide.md', 'Shipyard.html', 'Stations.html#stations', 'Damage-control.html',
            'Stations.html#boarding', 'Private-match.html'),
    'Docs/Private-match.html': ('Stations.html#crew', 'Stations.html#stations',
                                'Stations.html#boarding', 'Field-guide.md'),
    'Docs/Handbook.html': ('First-voyage.html', 'Shipyard.html', 'Private-match.html', 'Stations.html',
                           'Damage-control.html', 'Private-match.html#recovery', 'Fire-control.html', 'Field-guide.md'),
}


def markdown(text, source, errors):
    """The project's inline Markdown links and ATX heading anchors, not code samples."""
    links, ids, fence = [], set(), False
    text = re.sub(r'<!--.*?(?:-->|\Z)', lambda m: '\n' * m[0].count('\n'), text, flags=re.S)
    for line, row in enumerate(text.splitlines(), 1):
        if row.lstrip().startswith(('```', '~~~')):
            fence = not fence
        if fence:
            continue
        row = re.sub(r'`[^`]*`', '', row)
        if re.match(r'^#{1,6} ', row):
            slug = re.sub(r'[^\w -]', '', row.strip('# ').lower()).replace(' ', '-')
            ids.add(slug)
        if re.search(r'!\[|<(?:https?:|img\b|a\s|script\b|link\b|iframe\b)|^\s*\[[^\]]+\]:', row, re.I):
            errors.append(f'{source}:{line}: unsupported image or non-inline Markdown link; use [label](relative-path)')
        for url in re.findall(r'(?<!!)\[[^\]]+\]\(\s*([^)]*)\)', row):
            links.append((line, unescape(url.split(' "')[0].strip().strip('<>'))))
    return links, ids


def resolve(source, url):
    path, sep, fragment = url.partition('#')
    if not url or (sep and not fragment) or re.search(r'%(?![0-9a-fA-F]{2})|%2f|%5c', url, re.I):
        raise ValueError('unsafe or empty link')
    path, fragment = unquote(path, errors='strict'), unquote(fragment, errors='strict')
    if path.startswith('/') or re.search(r'[\\:?\x00-\x1f]|//', path) or path.endswith('/'):
        raise ValueError('unsafe external or nonportable link')
    if not path:
        return source, fragment
    parts = source.split('/')[:-1]
    for part in path.split('/'):
        if part == '..':
            if not parts:
                raise ValueError('unsafe link escapes the package')
            parts.pop()
        elif part != '.':
            parts.append(part)
    target = '/'.join(parts)
    if target not in (*REQUIRED, *COMPANIONS):
        if target.casefold() in (p.casefold() for p in (*REQUIRED, *COMPANIONS)):
            raise ValueError('case mismatch')
        raise ValueError('missing or unapproved package target')
    return target, fragment


def check_links(root, docs, report):
    errors = report['errors']
    refs, ids, routes, cards = {}, {}, {}, {}
    if 'Docs/Field-guide.md' in docs and 'field guide' not in docs['Docs/Field-guide.md'].splitlines()[0].lower():
        errors.append('Docs/Field-guide.md: expected the original field guide heading')
    if 'Docs/Notices.txt' in docs:
        notices = docs['Docs/Notices.txt']
        if 'THIRD-PARTY NOTICES' not in notices.splitlines()[0]:
            errors.append('Docs/Notices.txt: expected third-party notices heading')
        # Shared credit pointers only; the plain URL citations are not web dependencies.
        for credit in CREDITS:
            if credit not in notices:
                errors.append(f'Docs/Notices.txt: missing credit or case mismatch: {credit}')
            try:
                exact(root, credit)
            except (OSError, ValueError) as problem:
                errors.append(f'Docs/Notices.txt: {problem}')
    for name, text in docs.items():
        if name in CARDS:
            page = Card(name, errors)
            page.parse(text, CARDS[name])
            cards[name] = {'images': page.images, 'fonts': page.fonts, 'ids': len(page.ids), 'idrefs': len(page.refs)}
            refs[name], ids[name] = page.links, page.ids
        elif name.endswith('.md'):
            refs[name], ids[name] = markdown(text, name, errors)
    for source, links in refs.items():
        routes[source] = []
        for line, url in links:
            try:
                name, fragment = resolve(source, url)
                if name in COMPANIONS:
                    file = exact(root, name)
                    if fragment and name.endswith('.md'):
                        ids[name] = markdown(file.read_text(encoding='utf-8-sig'), name, errors)[1]
                elif name not in docs:
                    raise ValueError(f'missing {name}')
                if fragment and fragment not in ids.get(name, set()):
                    raise ValueError('missing fragment')
                routes[source].append(name + ('#' + fragment if fragment else ''))
            except (OSError, ValueError) as problem:
                errors.append(f'{source}:{line}: {problem}: {url[:120]!r}')
    for source, exits in EXITS.items():
        if source not in routes:
            continue
        for link in exits:
            if 'Docs/' + link not in routes[source]:
                errors.append(f'{source}: missing shortcut to {link}')
    landings = routes.get(README, [])
    if README in docs:
        if FIRST not in landings and FIRST + '#choose' not in landings:
            errors.append(f'{README}: missing start link to {FIRST}')
        for guide in GUIDES:
            if not any(link.partition('#')[0] == guide for link in landings):
                errors.append(f'{guide}: unreachable directly from {README}')
    report['routes'] = routes
    report['cards'] = cards
    report['links'] = sum(map(len, routes.values()))


def browser_check(root, report):
    """Run only reviewed copies, with no siblings, in an isolated browser profile."""
    here = Path(__file__).resolve().parent
    evidence = here.parents[1] / 'Evidence/GuidePack'
    evidence.mkdir(exist_ok=True, parents=True)
    links = {url for routes in report['routes'].values() for url in routes}
    with tempfile.TemporaryDirectory(prefix='browser-', dir=evidence) as tmp:
        jobs = []
        for i, name in enumerate(CARDS):
            data = exact(root, name).read_bytes()
            if hashlib.sha256(data).hexdigest() != report['sha256'][name]:
                raise ValueError(f'file changed during audit: {name}')
            path = Path(tmp) / f'Captain #{i} – 100%' / name
            path.parent.mkdir(parents=True)
            path.write_bytes(data)
            fragments = sorted(url.partition('#')[2] for url in links if url.startswith(name + '#'))
            jobs.append({'name': name, 'path': str(path), 'fragments': fragments, 'heading': CARDS[name][0],
                         'expected': report['cards'][name], 'routes': report['routes'][name]})
        result = subprocess.run(['node', here / 'offline.mjs'], cwd=here, input=json.dumps(jobs),
                                env={**os.environ, 'TMP': tmp, 'TEMP': tmp, 'TMPDIR': tmp},
                                encoding='utf-8', capture_output=True, timeout=60)
        if result.returncode:
            raise ValueError(f'browser unavailable or failed: {result.stderr[:650]}')
        report['browser'] = json.loads(result.stdout)
        report['errors'].extend(report['browser']['errors'])


def audit(root: Path, browser=False):
    errors, files, docs = [], {}, {}
    report = {'errors': errors, 'sha256': files}
    if str(root).startswith(('\\\\', '//')) or not root.is_dir():
        errors.append('expected a local extracted folder containing README.md and Docs/')
        return report
    for name in REQUIRED:
        try:
            data = exact(root, name).read_bytes()
            text = data.decode('utf-8-sig')
            if not text.strip():
                raise ValueError(f'empty: {name}')
            files[name] = hashlib.sha256(data).hexdigest()
            docs[name] = text
        except (OSError, ValueError) as problem:
            errors.append(f'{name}: {problem}')
    if any(name in docs for name in GUIDES):
        for path in (root / 'Docs').iterdir():
            if path.suffix.lower() in ('.htm', '.html') and 'Docs/' + path.name not in CARDS:
                errors.append(f'unreviewed guide: Docs/{path.name}')
    if any(p.name.casefold() == 'sha256sums.txt' for p in root.iterdir()):
        try:
            rows = exact(root, 'SHA256SUMS.txt').read_text(encoding='utf-8-sig').splitlines()
            names = [line.partition('  ')[2] for line in rows]
            for name in REQUIRED:
                if names.count(name) != 1:
                    errors.append(f'SHA256SUMS.txt: expected one entry for {name}')
        except (OSError, ValueError) as problem:
            errors.append(str(problem))
    check_links(root, docs, report)
    if browser and not errors:
        try:
            browser_check(root, report)
        except (OSError, ValueError, subprocess.TimeoutExpired) as problem:
            errors.append(f'browser: {problem}')
    return report


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('root', type=Path, help='extracted ZIP root, not Docs or its parent archive')
    parser.add_argument('--json', action='store_true')
    parser.add_argument('--browser', action='store_true', help='also open isolated copies in offline CPU-only Chrome')
    args = parser.parse_args()
    result = audit(args.root, browser=args.browser)
    if args.json:
        print(json.dumps(result, indent=2))
    elif result['errors']:
        for issue in result['errors']:
            print('FAIL:', issue)
    else:
        print(f"PASS: {len(GUIDES)} player documents, {result['links']} links from README and guides")
        if args.browser:
            cards = result['browser']['cards'].values()
            print(f"PASS: {len(cards)} isolated cards, {sum(len(c['landings']) for c in cards)} fragment landings, "
                  f"{sum(c['images'] for c in cards)} decoded images, {sum(c['fonts'] for c in cards)} fonts, "
                  f"{len(result['browser']['outsideRequests'])} outside requests")
    raise SystemExit(int(bool(result['errors'])))
