# Static tear parity

2978 hits scored independently on two clients. Full tape: 2978 sail hits / 8748 triggers. UV grid 720, 20 named curtains.

|Client / hull|Hits|Anchor X flips|Centroid X flips|Majority flips|60% opposite|75% opposite|Panel swaps|No through cut|Zero overlap¹|IoU < .50|Median IoU|5th pct|Max shift m|Swap fails|All fails|
|:--|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|
|GLB 02|913|0|3|3|0|0|0|0|0|0|0.919|0.847|0.117|0|0|
|GLB 05|700|0|0|0|0|0|0|0|0|0|0.908|0.868|0.036|0|0|
|GLB 10|576|0|0|0|0|0|0|0|0|0|0.943|0.903|0.033|0|0|
|GLB 24|789|1|1|1|0|0|0|0|0|0|0.924|0.880|0.115|0|0|
|GLB all|2978|1|4|4|0|0|0|0|0|0|0.921|0.866|0.117|0|0|
|SCF 02|913|0|3|5|0|0|0|0|0|0|0.717|0.603|0.633|0|0|
|SCF 05|700|0|0|0|0|0|0|0|0|0|0.723|0.616|0.517|0|0|
|SCF 10|576|0|0|0|0|0|0|0|0|0|0.835|0.754|0.251|0|0|
|SCF 24|789|1|8|5|0|0|0|0|0|0|0.749|0.625|0.511|0|0|
|SCF all|2978|1|11|10|0|0|0|0|0|0|0.746|0.620|0.633|0|0|

¹ Both cuts exist; no common removed area at registered addresses. Counts overlap. See Tests/FarTears/README.md for gate and methods.

## Witnesses

|Case|Client|Near → far|Port area near → far|Shift m|IoU|
|:--|:--|:--|--:|--:|--:|
|`24-01-6-06`|glb|Curtain_Afterimage → Curtain_Afterimage|50.9% → 49.6%|0.02|0.893|
|`02-11-6-35`|glb|Curtain_Topsail → Curtain_Topsail|50.1% → 49.7%|0.03|0.902|
|`02-04-6-44`|glb|Curtain_Moonwake → Curtain_Moonwake|50.3% → 47.6%|0.07|0.919|
|`02-04-6-34`|glb|Curtain_Moonwake → Curtain_Moonwake|50.2% → 48.8%|0.06|0.922|
|`24-06-5-35`|glb|Curtain_Cache → Curtain_Cache|100.0% → 100.0%|0.02|0.697|
|`05-11-6-37`|glb|Curtain_Scimitar → Curtain_Scimitar|100.0% → 100.0%|0.00|0.699|
|`24-04-6-43`|scf|Curtain_PixelSkull → Curtain_PixelSkull|48.4% → 57.8%|0.22|0.597|
|`24-02-6-36`|scf|Curtain_PixelSkull → Curtain_PixelSkull|62.0% → 48.5%|0.37|0.638|
|`02-07-5-06`|scf|Curtain_Moonwake → Curtain_Moonwake|45.8% → 50.4%|0.18|0.676|
|`02-11-6-35`|scf|Curtain_Topsail → Curtain_Topsail|53.0% → 44.8%|0.24|0.687|
|`24-07-6-48`|scf|Curtain_StaticCrown → Curtain_StaticCrown|45.5% → 50.2%|0.11|0.697|
|`02-02-6-35`|scf|Curtain_Moonwake → Curtain_Moonwake|44.0% → 50.4%|0.19|0.698|

## Residual movement

- GLB: minimum IoU 0.697061 (`24-06-5-35`); largest centroid shift 0.1166 m (`02-05-6-23`); largest anchor shift 0.1998 m (`24-05-5-34`).
- SCF: minimum IoU 0.506744 (`05-07-6-37`); largest centroid shift 0.6329 m (`02-08-5-14`); largest anchor shift 0.1998 m (`24-05-5-34`).

[All comparisons](coverage.csv) · [Paired inputs and witnesses](repro.json) · [Registration](curtains.csv) · [All fire commands and breaches](../hits.json) · [Input SHA-256](../sha256.json)
[GLB live near → far → near uniform checks](../handoff.json)
[SCF2 live near → far → near index and repair checks](../native-handoff.json)
