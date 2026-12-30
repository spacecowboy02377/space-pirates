"""Parse offline HTML. Only navigation can name another file; assets must be embedded."""
import base64
import json
import re
from html.parser import HTMLParser
from xml.etree import ElementTree

CSS_URL = re.compile(r'''url\(\s*(['"]?)(.*?)\1\s*\)''', re.I | re.S)
IDREFS = {'for', 'list', 'form', 'headers', 'aria-controls', 'aria-describedby', 'aria-labelledby',
          'aria-activedescendant', 'aria-details', 'aria-owns', 'aria-errormessage', 'aria-flowto'}
NO_TAGS = {'base', 'link', 'iframe', 'frame', 'object', 'embed', 'portal', 'form', 'audio', 'video'}
NO_ATTRS = {'srcset', 'imagesrcset', 'srcdoc', 'poster', 'action', 'formaction', 'ping', 'manifest',
            'background', 'archive', 'codebase', 'attributionsrc'}
NETWORK = re.compile(r'\b(fetch|XMLHttpRequest|WebSocket|EventSource|sendBeacon|importScripts|import|'
                     r'Worker|SharedWorker|RTCPeerConnection|WebTransport)\s*\(|\bhttps?://|'
                     r'\.(?:src|srcset|href|location)\s*=(?!=)', re.I)


def valid_asset(mime, data):
    if mime == 'image/png':
        return data.startswith(b'\x89PNG\r\n\x1a\n') and data.endswith(b'IEND\xaeB`\x82')
    if mime == 'image/jpeg':
        return data.startswith(b'\xff\xd8\xff') and data.endswith(b'\xff\xd9')
    if mime == 'image/webp':
        return data[:4] == b'RIFF' and data[8:12] == b'WEBP' and int.from_bytes(data[4:8], 'little') + 8 == len(data)
    if mime == 'font/woff2':
        return data[:4] == b'wOF2' and int.from_bytes(data[8:12], 'big') == len(data)
    if mime == 'image/svg+xml':
        root = ElementTree.fromstring(data)
        return root.tag.endswith('svg') and b'<?xml-stylesheet' not in data
    return False


class Card(HTMLParser):
    def __init__(self, name, errors):
        super().__init__()
        self.name, self.errors = name, errors
        self.ids, self.links, self.refs = set(), [], []
        self.section = self.script_id = None
        self.h1 = self.title = ''
        self.csp = self.css_present = self.measured = False
        self.images = self.fonts = self.scripts = 0

    def error(self, message):
        self.errors.append(f'{self.name}:{self.getpos()[0]}: {message}')

    def asset(self, url, kind):
        meta, _, payload = url.partition(',')
        if not meta.startswith('data:'):
            self.error(f'non-inline {kind}: {url[:95]!r}')
            return
        mime = meta[5:].removesuffix(';base64')
        try:
            data = base64.b64decode(payload, validate=True)
            if not meta.endswith(';base64') or not valid_asset(mime, data):
                raise ValueError
            if mime == 'font/woff2' and kind == 'CSS':
                self.fonts += 1
            elif mime.startswith('image/'):
                if mime == 'image/svg+xml':
                    svg = Card(self.name + ' [embedded SVG]', self.errors)
                    svg.parse(data.decode('utf-8'))
                    if svg.links or svg.scripts:
                        self.error('embedded SVG must be passive')
                self.images += 1
            else:
                raise ValueError
        except (ValueError, ElementTree.ParseError):
            self.error(f'invalid embedded {kind}: {mime[:60]}')

    def css(self, text):
        if re.search(r'@import\b|\b(?:image-set|src)\s*\(', text, re.I):
            self.error('CSS import or alternate source is not standalone')
        for _, url in CSS_URL.findall(text):
            if url.startswith('#'):
                self.refs.append((self.getpos()[0], url[1:]))
            else:
                self.asset(url, 'CSS')

    def meta(self, attrs):
        policy = attrs.get('http-equiv', '').lower()
        if policy == 'refresh':
            self.error('meta refresh redirection')
        if policy == 'content-security-policy':
            rules = [r.strip().lower().split() for r in attrs.get('content', '').split(';') if r.strip()]
            self.csp = ["default-src", "'none'"] in rules
            for key, *values in rules:
                if key in ('report-uri', 'report-to') or set(values) - {"'none'", "'unsafe-inline'", 'data:'}:
                    self.error(f'CSP permits non-inline sources: {key}')

    def handle_starttag(self, tag, attrs):
        a = {k: v or '' for k, v in attrs}
        if len(attrs) != len(a):
            self.error(f'duplicate attribute on <{tag}>')
        if 'id' in a:
            key = a['id']
            if key in self.ids or not key or key.split() != [key]:
                self.error(f'empty, invalid or duplicate id: {key!r}')
            self.ids.add(key)
        line = self.getpos()[0]
        if tag in ('a', 'area'):
            self.links.append((line, a.get('href', '')))
        elif tag in NO_TAGS:
            self.error(f'unsupported dependency <{tag}>')
        elif tag == 'meta':
            self.meta(a)
        elif tag == 'img':
            self.asset(a.get('src', ''), 'image src')
        elif tag == 'use' and not (a.get('href') or a.get('xlink:href')):
            self.error('missing SVG use href')
        if tag in ('style', 'script', 'title', 'h1'):
            self.section = tag
            self.script_id = a.get('id') if a.get('type') == 'application/json' else None
        for key, value in a.items():
            if key in IDREFS:
                self.refs.extend((line, name) for name in value.split())
            elif key in ('href', 'xlink:href'):
                if key == 'href' and tag in ('a', 'area'):
                    continue
                if value.startswith('#'):
                    self.refs.append((line, value[1:]))
                else:
                    self.error(f'non-inline {tag} {key}: {value[:95]!r}')
            elif key in NO_ATTRS or key.startswith('on') or (key == 'src' and tag != 'img'):
                self.error(f'unsupported dependency <{tag} {key}>')
            elif key == 'style' or (key != 'src' and 'url(' in value.lower()):
                self.css(value)

    def handle_endtag(self, tag):
        if tag == self.section:
            self.section = None

    def handle_data(self, data):
        if self.section == 'style':
            self.css_present |= bool(data.strip())
            self.css(data)
        elif self.section == 'h1':
            self.h1 += data
        elif self.section == 'title':
            self.title += data
        elif self.section == 'script' and self.script_id == 'measurements':
            try:
                self.measured = len(json.loads(data)['passes']) >= 576
            except (KeyError, TypeError, ValueError):
                self.error('invalid fire control measurements')
        elif self.section == 'script' and data.strip():
            self.scripts += 1
            if NETWORK.search(data):
                self.error('script network API or URL assignment')

    def parse(self, text, expected=None):
        self.feed(text)
        self.close()
        for line, key in self.refs:
            if key not in self.ids:
                self.errors.append(f'{self.name}:{line}: missing ID reference #{key}')
        if expected is None:  # the inline SVG has its own ID namespace
            return
        heading, images, fonts = expected
        if not self.csp:
            self.error("missing restrictive CSP default-src 'none'")
        if not self.css_present or not text.rstrip().endswith('</html>'):
            self.error('incomplete HTML or missing styles')
        if self.h1.strip() != heading or heading.casefold() not in self.title.casefold():
            self.error(f'wrong heading/title: expected {heading}')
        if self.images < images or self.fonts < fonts:
            self.error(f'missing inline media: need at least {images} images and {fonts} fonts')
        if self.name not in ('Docs/Damage-control.html', 'Docs/Private-match.html', 'Docs/Handbook.html') and not self.scripts:
            self.error('missing interactive script')
        if self.name == 'Docs/Fire-control.html' and not self.measured:
            self.error('missing fire control measurements')
