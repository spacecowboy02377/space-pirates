"""Opt-in wording experiment. Never edit or copy back to Playtest."""


def stage(root, work):
    def copy(relative, before, after):
        source = root / 'Playtest' / relative
        text = source.read_text(encoding='utf-8-sig')
        if text.count(before) != 1:
            raise ValueError(f'{relative}: proposal context changed; review the experiment before rerunning')
        with (work / source.name).open('x', encoding='utf-8', newline='\n') as output:
            output.write(text.replace(before, after))

    copy('src/flight.js', 'Solo equipment saves at port.  F1 opens the field guide.',
         'Auto-loads this hull’s last port save, if any. F1: guide.')
    recovery = 'if(recovered&&!cfg.fresh)game.Warn($"Recovered solo design {p.design:00} from backup.");'
    boundary = '\n            }else{'
    copy('Host/Bridge.cs', recovery + boundary, recovery + '''
                else if(cfg.fresh)game.Warn($"Hull {p.design:00} · Fresh start. Docking replaces any port save.");
                else if(entry!=null)game.Warn($"Hull {p.design:00} · Port save loaded.");
                else game.Warn($"Hull {p.design:00} · No port save yet. Dock to save.");''' + boundary)
