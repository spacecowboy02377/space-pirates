"""Materialize the proposed one-file unified diff in a private working directory. No git."""
import re
from managed import OUT,ROOT


def apply(work):
    delta=(OUT/'flight.diff').read_text(encoding='utf-8').splitlines(keepends=True)
    original=(ROOT/'Playtest/src/assets.js').read_text(encoding='utf-8').splitlines(keepends=True)
    assert delta[:2]==['--- a/Playtest/src/assets.js\n','+++ b/Playtest/src/assets.js\n']
    output=[];at=0;i=2
    while i<len(delta):
        h=re.fullmatch(r'@@ -(\d+),(\d+) \+(\d+),(\d+) @@\n',delta[i]);i+=1
        start,old,newstart,new=map(int,h.groups());start-=1
        assert at<=start
        output.extend(original[at:start]);at=start
        assert len(output)==newstart-1
        while i<len(delta) and not delta[i].startswith('@@ '):
            line=delta[i];i+=1
            if line[0] in ' -':
                if original[at]!=line[1:]:raise ValueError(f'Patch context changed at line {at+1}')
                at+=1
            if line[0] in ' +':output.append(line[1:])
        assert at==start+old and len(output)==newstart-1+new
    output.extend(original[at:]);file=work/'candidate.js'
    file.write_text(''.join(output),encoding='utf-8',newline='\n')
    return file
