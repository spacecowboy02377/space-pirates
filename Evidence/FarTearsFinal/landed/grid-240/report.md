# Static tear parity

2978 hits scored independently on two clients. Full tape: 2978 sail hits / 8748 triggers. UV grid 240, 20 named curtains.

|Client / hull|Hits|Anchor X flips|Centroid X flips|Majority flips|60% opposite|75% opposite|Panel swaps|No through cut|Zero overlap¹|IoU < .50|Median IoU|5th pct|Max shift m|Swap fails|All fails|
|:--|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|
|GLB 02|913|0|3|3|0|0|0|0|0|0|0.919|0.848|0.118|0|0|
|GLB 05|700|0|0|0|0|0|0|0|0|0|0.907|0.868|0.035|0|0|
|GLB 10|576|0|0|0|0|0|0|0|0|0|0.942|0.905|0.035|0|0|
|GLB 24|789|1|1|1|0|0|0|0|0|0|0.924|0.881|0.114|0|0|
|GLB all|2978|1|4|4|0|0|0|0|0|0|0.921|0.867|0.118|0|0|
|SCF 02|913|0|5|3|0|0|0|0|0|43|0.668|0.505|0.676|0|43|
|SCF 05|700|0|0|0|0|0|0|0|0|31|0.679|0.513|1.022|0|31|
|SCF 10|576|0|0|0|0|0|0|0|0|1|0.766|0.641|0.258|0|1|
|SCF 24|789|1|6|6|0|0|0|0|0|18|0.697|0.548|0.463|0|18|
|SCF all|2978|1|11|9|0|0|0|0|0|93|0.697|0.537|1.022|0|93|

¹ Both cuts exist; no common removed area at registered addresses. Counts overlap. See Tests/FarTears/README.md for gate and methods.

## Witnesses

|Case|Client|Near → far|Port area near → far|Shift m|IoU|
|:--|:--|:--|--:|--:|--:|
|`24-01-6-06`|glb|Curtain_Afterimage → Curtain_Afterimage|50.9% → 49.7%|0.02|0.893|
|`02-11-6-35`|glb|Curtain_Topsail → Curtain_Topsail|50.1% → 49.6%|0.03|0.903|
|`02-04-6-44`|glb|Curtain_Moonwake → Curtain_Moonwake|50.2% → 47.7%|0.07|0.919|
|`02-04-6-34`|glb|Curtain_Moonwake → Curtain_Moonwake|50.2% → 48.9%|0.06|0.926|
|`24-06-5-35`|glb|Curtain_Cache → Curtain_Cache|100.0% → 100.0%|0.02|0.697|
|`05-11-6-37`|glb|Curtain_Scimitar → Curtain_Scimitar|100.0% → 100.0%|0.01|0.702|
|`24-11-6-44`|scf|Curtain_PixelSkull → Curtain_PixelSkull|53.7% → 36.7%|0.35|0.317|
|`24-04-6-43`|scf|Curtain_PixelSkull → Curtain_PixelSkull|45.9% → 63.1%|0.37|0.389|
|`02-04-5-77`|scf|Curtain_Topsail → Curtain_Topsail|41.1% → 50.9%|0.29|0.506|
|`24-05-6-54`|scf|Curtain_PixelSkull → Curtain_PixelSkull|57.0% → 49.7%|0.11|0.581|
|`02-11-5-27`|scf|Curtain_Royals → Curtain_Royals|43.8% → 54.4%|0.20|0.638|
|`24-02-5-35`|scf|Curtain_Violet → Curtain_Violet|51.0% → 48.3%|0.22|0.646|

[All comparisons](coverage.csv) · [Paired inputs and witnesses](repro.json) · [Registration](curtains.csv) · [All fire commands and breaches](../hits.json) · [Input SHA-256](../sha256.json)
[GLB live near → far → near uniform checks](../handoff.json)
