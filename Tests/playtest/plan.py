"""Prints the GitHub Actions matrix: scenarios from the argument, else from run.json next to this file."""
import json, os, re, sys
arg = sys.argv[1] if len(sys.argv) > 1 else ''
names = [s.strip() for s in arg.split(',') if s.strip()]
if not names:
    names = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'run.json')))['scenarios']
names = [n for n in names if re.fullmatch(r'[a-z0-9_-]{1,30}', n)]
print('matrix=' + json.dumps({'scenario': names}))
