#!/usr/bin/env python3
"""Rebuilds the app's About content from the website. Run after editing AboutPage.tsx:

    python3 ios/Tools/generate-about.py
"""
import html, json, re, shutil
from pathlib import Path

root = Path(__file__).resolve().parents[2]
web = root / 'frontend'
out = root / 'ios/FlatHolmGulls/FlatHolmGulls/Resources/About'
source = (web / 'src/pages/AboutPage.tsx').read_text()


def clean(jsx):
    jsx = re.sub(r"\{' '\}", ' ', jsx)
    jsx = re.sub(r'\s+', ' ', jsx)
    jsx = jsx.replace('<br />', '\n')

    def link(m):
        href = re.search(r'(?:to|href)="([^"]+)"', m.group(1)).group(1)
        if href.startswith('/'):
            href = 'https://flatholmgulls.com' + href
        return '[%s](%s)' % (m.group(2).strip(), href)

    jsx = re.sub(r'<(?:Link|a)\b([^>]*)>(.*?)</(?:Link|a)>', link, jsx)
    assert '<' not in jsx and '{' not in jsx, 'Unsupported markup: ' + jsx
    return '\n'.join(line.strip() for line in html.unescape(jsx).split('\n')).strip()


def attribute(tag, name):
    m = re.search(r"\b%s(?:=\"|: ')([^\"']*)" % name, tag)
    return m.group(1) if m else None


images = {}


def image(src, alt, width, height):
    original = web / 'public' / src.lstrip('/')
    smaller = original.with_name(original.stem + '-900w' + original.suffix)
    assert images.setdefault(original.name, src) == src, 'Duplicate file name: ' + src
    shutil.copyfile(smaller if smaller.exists() else original, out / original.name)
    return {'file': original.name, 'alt': alt, 'aspect': int(width) / int(height)}


teams = {
    name: re.findall(r"'([^']+)'", body)
    for name, body in re.findall(r'const (TEAM_\w+) = \[(.*?)\];', source, re.S)
}

token = re.compile(
    r'<CardHeading title="(?P<title>[^"]+)" year="(?P<year>\d+)" />'
    r'|<(?P<h>h[345]) className=\{H\d\}>(?P<htext>.*?)</h[345]>'
    r'|(?P<figure><Figure\b(?:[^\n]*/>|.*?\n        />))'
    r'|(?P<pair><FigurePair\b.*?\n        />)'
    r'|<TeamList names=\{(?P<team>\w+)\} />'
    r'|\{(?P<mapped>TEAM_\w+)\.map'
    r'|<figure className="my-6">(?P<map>.*?)</figure>'
    r'|<p(?: className=(?:\{P\}|"(?P<pclass>[^"]*)"))?>(?P<p>.*?)</p>',
    re.S)

blocks = []
article = source[source.index('export function AboutPage'):]
for m in token.finditer(article):
    if m['title']:
        blocks.append({'kind': 'season', 'text': m['title'], 'year': m['year']})
    elif m['h']:
        blocks.append({'kind': m['h'], 'text': clean(m['htext'])})
    elif m['figure']:
        tag = m['figure']
        fragment = re.search(r'caption=\{\s*<>(.*?)</>\s*\}', tag, re.S)
        caption = clean(fragment.group(1)) if fragment else attribute(tag, 'caption')
        picture = image(attribute(tag, 'src'), attribute(tag, 'alt'),
                        re.search(r'width=\{(\d+)\}', tag)[1], re.search(r'height=\{(\d+)\}', tag)[1])
        blocks.append({'kind': 'figure', 'text': html.unescape(caption), 'images': [picture]})
    elif m['pair']:
        tag = m['pair']
        pictures = [
            image(attribute(item, 'src'), attribute(item, 'alt'),
                  re.search(r'width: (\d+)', item)[1], re.search(r'height: (\d+)', item)[1])
            for item in re.findall(r'\{ src:.*?\}', tag)
        ]
        blocks.append({'kind': 'figure', 'text': attribute(tag, 'caption'), 'images': pictures})
    elif m['team'] or m['mapped']:
        blocks.append({'kind': 'list', 'items': teams[m['team'] or m['mapped']]})
    elif m['map'] is not None:
        caption = re.search(r'<figcaption[^>]*>(.*?)</figcaption>', m['map'], re.S)[1]
        blocks.append({'kind': 'map', 'text': clean(caption)})
    else:
        kind = 'signature' if 'text-right' in (m['pclass'] or '') else 'p'
        blocks.append({'kind': kind, 'text': clean(m['p'])})

# Fail loudly if the page gains something this script does not understand.
assert sum(len(b['images']) for b in blocks if b['kind'] == 'figure') == \
    len(re.findall(r"src(?:=\"|: ')/about/", article)), 'A photo was missed'
assert sum(b['kind'] in ('p', 'signature') for b in blocks) == len(re.findall(r'<p[ >]', article)), 'A paragraph was missed'

(out / 'about-content.json').write_text(json.dumps(blocks, ensure_ascii=False, indent=1) + '\n')

points = re.findall(r"\[\s*(-?[\d.]+),\s*(-?[\d.]+),\s*'([^']+)'", (web / 'src/data/sightings2025.ts').read_text())
(out / 'sightings-2025.json').write_text(
    json.dumps([{'latitude': float(a), 'longitude': float(b), 'ring': r} for a, b, r in points]) + '\n')

print(len(blocks), 'blocks,', len(images), 'photos,', len(points), 'map points')
