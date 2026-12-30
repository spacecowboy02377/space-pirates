// Pass the host application's GLTFLoader; no extra Three.js copy, codecs, shader patches or requests.
const keys = new Set(['Captain', 'Officer', 'Crew', 'Port', 'Market']);

/** Create a cache per loader / asset base. Each instance owns its transform, but not its materials or buffers. */
export function makeHarbor(loader, base = new URL('./', import.meta.url)) {
  const templates = new Map();
  const folder = new URL(base, import.meta.url);
  if (!folder.pathname.endsWith('/')) folder.pathname += '/';
  return {
    async create(model) {
      if (!keys.has(model)) throw new RangeError(`Unknown harbor model: ${model}`);
      let template = templates.get(model);
      if (!template) {
        const url = new URL(`${model}.glb`, folder);
        template = loader.loadAsync(url.href).then(({scene}) => {
          scene.name = model;
          return scene;
        }).catch(error => {
          if (templates.get(model) === template) templates.delete(model);
          throw error;
        });
        templates.set(model, template);
      }
      return (await template).clone(true);
    },
    // Call only after all instances have left the scene. Materials are opaque and shared by reference.
    async dispose() {
      const pending = [...templates.values()];
      templates.clear();
      for (const result of await Promise.allSettled(pending)) {
        if (result.status !== 'fulfilled') continue;
        result.value.traverse(node => {
          if (!node.isMesh) return;
          node.geometry.dispose();
          node.material.dispose();
        });
      }
    },
  };
}
