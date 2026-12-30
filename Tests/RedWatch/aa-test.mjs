// Same lights on both sides: measure renderer noise with the complete production scene.
process.argv.push('--same-light-control');
await import('./browser.mjs');
