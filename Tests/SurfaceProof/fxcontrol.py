"""Generate a recorder boundary in the private tree. Do not edit the checked-in Record.cs."""
import json
import shutil

# The fixtures come from the active Cutter, CombatArt, Fencing and Grapnels call sites.
EFFECTS = '''
        var effects = new Dictionary<string,float[]>();
        void Observe(string key,string hex,float amount) => effects[hex]=StageKit.Surface(key,hex,amount).emission.Rgb();
        Observe("metal","304657",.15f); Observe("glass","71CEFF",1.75f); Observe("glass","FF7B2E",2f);
        Observe("glass","FF642D",2.2f); Observe("glass","3AFCE9",3.2f); Observe("glass","63FEED",4.6f);
        Observe("pulse","26C8FF",1.6f); Observe("pulse","36ECE0",1.07f);
        File.WriteAllText("effects.json",JsonSerializer.Serialize(effects));
'''


def observe(managed,work,adapt_fittings=False):
    folder=work/'boundary';folder.mkdir()
    source=(managed.HERE/'Record.cs').read_text(encoding='utf-8-sig')
    anchor='File.WriteAllText("native.json"'
    assert source.count(anchor)==1
    source=source.replace(anchor,EFFECTS+'        '+anchor)
    if adapt_fittings:
        # Record.cs calls the same helper as StageKit.Fittings, not CombineMeshes.
        # Route the fitting samples through the new entry point only in the private arm.
        selector='StageKit.Surface(g.Key.surface,g.Key.hex,g.Key.glow)'
        assert source.count(selector)==1
        source=source.replace(selector,selector.replace('StageKit.Surface','StageKit.FittingSurface'))
    (folder/'Record.cs').write_text(source,encoding='utf8')
    shutil.copyfile(managed.HERE/'Settings.cs',folder/'Settings.cs')
    original=managed.HERE
    try:
        managed.HERE=folder
        policy=managed.probe(work)
    finally:
        managed.HERE=original
    return policy,json.loads((work/'effects.json').read_bytes())
