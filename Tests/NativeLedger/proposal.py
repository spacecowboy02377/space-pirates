"""Parent review only. Stage editor-free experiments; never modify Unity or a project file."""
from difflib import unified_diff


RETRY = '''            // Retry a failed port transaction before the next action can cast off
            // or change the paid record. Idle Update retries remain rate limited.
            if(saveFailed)Save(true);
'''
READ = '''            string canonical=Codec.Print(e);
            if(text==canonical)return true;
            // A full, reformatted ledger can have an older valid .bak. Never
            // mistake field order, whitespace or extensions for lost progress.
            try{
                var record=Fields(text);
                var names=new System.Collections.Generic.HashSet<XName>();
                foreach(var field in record.Elements())if(!names.Add(field.Name))return false;
                foreach(var field in Fields(canonical).Elements())
                    if(!XNode.DeepEquals(field,record.Element(field.Name)))return false;
                return true;
            }catch(XmlException){return false;}
'''
FIELDS = '''#if UNITY_5_3_OR_NEWER
        static XElement Fields(string json){
            using var reader=JsonReaderWriterFactory.CreateJsonReader(System.Text.Encoding.UTF8.GetBytes(json),
                new XmlDictionaryReaderQuotas{MaxDepth=16,MaxStringContentLength=1024*1024});
            return XElement.Load(reader);
        }
#endif
'''


def stage(sources, work, out, evidence):
    result = list(sources)
    def replace(relative, edits):
        source = next(p for p in sources if p.as_posix().endswith('/'+relative))
        path = 'Unity/Assets/Scripts/' + relative
        old = text = source.read_text(encoding='utf-8-sig')
        for before, after in edits:
            if text.count(before) != 1:
                raise SystemExit(f'{path}: source anchor changed. Review patch before reuse.')
            text = text.replace(before, after)
        copy = work / source.name
        copy.write_text(text, encoding='utf-8', newline='\n')
        result[result.index(source)] = copy
        if evidence:
            diff = unified_diff(old.splitlines(True), text.splitlines(True), 'a/'+path, 'b/'+path)
            (out/(source.name+'.patch')).write_text(''.join(diff), encoding='utf-8', newline='\n')
    press = '            Panel.Press(key,Trim.x,Trim.y);Save();Info=Panel.View();'
    replace('Client/Flight.cs', [('saveFailed=false;Announce("Loadout saved at port");',
                                  'saveFailed=false;nextSave=0;Announce("Loadout saved at port");'),
                                 (press, RETRY + press)])
    native = '''            // Both the original PlayerPrefs save and this ledger are emitted by
            // JsonUtility. Require the entire record, not its default-filled decode.
            return text==Codec.Print(e);
'''
    replace('Session/SoloSlot.cs', [('#if !UNITY_5_3_OR_NEWER\nusing System.Collections.Generic;',
                                    '#if UNITY_5_3_OR_NEWER\nusing System.Runtime.Serialization.Json;\nusing System.Xml;\nusing System.Xml.Linq;\n#else\nusing System.Collections.Generic;'),
                                   (native, READ), ('        static bool Missing(', FIELDS+'        static bool Missing(')])
    return result
