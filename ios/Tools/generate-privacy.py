#!/usr/bin/env python3
"""Rebuilds the app's Privacy notice from the website, so it can be read offline.
Run after editing PrivacyPage.tsx:

    python3 ios/Tools/generate-privacy.py
"""
import html, json, re
from pathlib import Path

root = Path(__file__).resolve().parents[2]
web = root / 'frontend'
out = root / 'ios/FlatHolmGulls/FlatHolmGulls/Resources/Privacy'
out.mkdir(parents=True, exist_ok=True)
source = (web / 'src/pages/PrivacyPage.tsx').read_text()
contact = (web / 'src/data/contact.ts').read_text()

constants = dict(re.findall(r"const (\w+) = '([^']*)';", source))
constants['CONTACT_EMAIL'] = re.search(r"CONTACT_EMAIL = '([^']+)'", contact).group(1)


def resolve(expr):
    """Turns an href expression such as `X_URL` or `{`mailto:${CONTACT_EMAIL}`}` into a URL."""
    expr = expr.strip()
    if expr.startswith('{') and expr.endswith('}'):
        expr = expr[1:-1].strip()
    if expr.startswith('`'):
        return re.sub(r'\$\{(\w+)\}', lambda m: constants[m.group(1)], expr.strip('`'))
    if expr.startswith('"') and expr.endswith('"'):
        return expr[1:-1]
    return constants[expr]


def clean(jsx):
    # JSX drops whitespace that holds a line break next to a tag or an explicit {' '}; only
    # spaces on the same line survive. Keep the explicit spaces behind a placeholder meanwhile.
    jsx = re.sub(r"\{' '\}", '\x00', jsx)
    jsx = re.sub(r'\s*\n\s*(?=[<\x00])|(?<=[>\x00])\s*\n\s*', '', jsx)
    jsx = re.sub(r'\s+', ' ', jsx).replace('\x00', ' ')
    jsx = re.sub(r'<strong\b[^>]*>(.*?)</strong>', r'**\1**', jsx)

    def link(m):
        attrs = m.group(1)
        href = re.search(r'href=("[^"]*"|\{`[^`]*`\}|\{\w+\})', attrs).group(1)
        return '[%s](%s)' % (m.group(2).strip(), resolve(href))

    jsx = re.sub(r'<(?:ExternalLink|a)\b([^>]*)>(.*?)</(?:ExternalLink|a)>', link, jsx)
    jsx = jsx.replace('{CONTACT_EMAIL}', constants['CONTACT_EMAIL'])
    assert '<' not in jsx and '{' not in jsx, 'Unsupported markup: ' + jsx
    return html.unescape(jsx).strip()


article = source[source.index('<article'):source.index('</article>')]
blocks = []
token = re.compile(
    r'<Section title="(?P<title>[^"]+)">'
    r'|<ul className=\{LIST\}>(?P<ul>.*?)</ul>'
    r'|<p className=\{P\}>(?P<p>.*?)</p>', re.S)
for m in token.finditer(article):
    if m['title']:
        blocks.append({'kind': 'h2', 'text': m['title']})
    elif m['ul'] is not None:
        items = [clean(i) for i in re.findall(r'<li>(.*?)</li>', m['ul'], re.S)]
        blocks.append({'kind': 'list', 'items': items})
    else:
        blocks.append({'kind': 'p', 'text': clean(m['p'])})

# Fail loudly if the page gains something this script does not understand.
assert sum(b['kind'] == 'h2' for b in blocks) == article.count('<Section title='), 'A section was missed'
assert sum(b['kind'] == 'p' for b in blocks) == len(re.findall(r'<p className=\{P\}>', article)), 'A paragraph was missed'
assert sum(len(b['items']) for b in blocks if b['kind'] == 'list') == article.count('<li>'), 'A list item was missed'

document = {'updated': constants['LAST_UPDATED'], 'blocks': blocks}
(out / 'privacy-content.json').write_text(json.dumps(document, ensure_ascii=False, indent=1) + '\n')
print(len(blocks), 'blocks, last updated', constants['LAST_UPDATED'])
