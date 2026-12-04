# Rewrites the icon table in Vocab/PixelIcons.cs from art/icons.txt.
# Usage (from the source folder): python3 art/generate.py
import re
icons=[]; cur=None
for line in open('art/icons.txt',encoding='utf-8'):
    line=line.rstrip('\n')
    if not line or line.startswith('# '): continue
    if ' ' in line:
        n,c,col=line.split(); cur={'n':n,'c':c,'col':col,'r':[]}; icons.append(cur)
    else: cur['r'].append(line)
for i in icons:
    assert len(i['r'])==16 and all(len(r)==16 for r in i['r']), i['n']
entries=[]
for i in icons:
    rows=',\n                    '.join('"%s"'%r for r in i['r'])
    entries.append('''            new Art
            {
                Name = "%s", Category = "%s", Color = "%s", Rows = new[]
                {
                    %s
                }
            }''' % (i['n'],i['c'],i['col'],rows))
path='Vocab/PixelIcons.cs'
s=open(path,encoding='utf-8').read()
start=s.index('private static readonly Art[] All =\n        {\n')+len('private static readonly Art[] All =\n        {\n')
end=s.index('\n        };\n\n        private static readonly Dictionary')
s=s[:start]+',\n'.join(entries)+s[end:]
open(path,'w',encoding='utf-8').write(s)
print(len(icons),'icons written')
