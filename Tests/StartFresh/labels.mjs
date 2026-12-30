// Match meaning, not a particular punctuation or one proposed sentence.
const refused=/\b(?:not|never|failed|failure|cannot|unable|couldn['’]t|can['’]t|isn['’]t|won['’]t)\b/i;
const bank=/\b(?:save|saves|saved|loadout|ledger)\b/i;
const port=/\b(?:port|anchorage|dock(?:ed|ing)?)\b/i;
const restored=/\b(?:auto[- ]?)?(?:loaded|restored|resumed|continued)\b/i;
const first=/\b(?:(?:new|fresh|first) (?:solo )?(?:voyage|game|start)|no (?:previous |existing |prior )?(?:port )?save)\b/i;
const replace=/\b(?:replac|overwrit|reset|eras)\w*\b/i;
const hullId=/\b(?:hull|design|ship|vessel)\s*#?\s*(\d+)\b/i;

export function autoLoad(text){
  return !refused.test(text) && bank.test(text) && port.test(text) &&
    /\b(?:(?:auto[- ]?|automatically )(?:load|restore|resume)s?|loads|restores|resumes|continues)\b/i.test(text) &&
    /\b(?:this|each|selected|chosen|your|per)[ -](?:hull|design|ship|vessel)\b/i.test(text) &&
    /\b(?:if|when available|any|existing|where present)\b/i.test(text);
}

export function receipt(kind,design,text){
  const hull=text.match(hullId);
  if(!hull||Number(hull[1])!==design||refused.test(text)||/\bbackup\b/i.test(text))return false;
  if(kind==='loaded')return restored.test(text)&&bank.test(text)&&!first.test(text)&&!replace.test(text);
  if(kind==='new')return first.test(text)&&!restored.test(text)&&!replace.test(text);
  if(kind==='explicit')return replace.test(text)&&bank.test(text)&&/\bdock(?:ing|s)?\b/i.test(text)&&!restored.test(text);
  throw new Error('Unknown receipt kind: '+kind);
}

export function contradicts(kind,design,text){
  const hull=text.match(hullId);
  if(hull&&Number(hull[1])!==design)return true;
  if(/\b(?:backup|recovered)\b/i.test(text))return true;
  if(kind==='loaded')return first.test(text)||replace.test(text)||(restored.test(text)&&refused.test(text));
  return restored.test(text)||(kind==='new'&&replace.test(text));
}

export function resetAction(label){
  const text=label.replace(/([a-z])([A-Z])/g,'$1 $2').replace(/[-_]/g,' ');
  return /\b(?:fresh|reset|start over|new (?:game|voyage)|(?:replace|delete|erase|overwrite|clear|wipe)\b[^.]{0,32}\b(?:save|slot|progress|ledger))\b/i.test(text);
}
