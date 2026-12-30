# Static tear parity

2978 hits scored independently on two clients. Full tape: 2978 sail hits / 8748 triggers. UV grid 240, 20 named curtains.

|Client / hull|Hits|Anchor X flips|Centroid X flips|Majority flips|60% opposite|75% opposite|Panel swaps|No through cut|Zero overlap¹|IoU < .50|Median IoU|5th pct|Max shift m|Swap fails|All fails|
|:--|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|
|GLB 02|913|0|3|3|0|0|0|0|0|0|0.919|0.848|0.118|0|0|
|GLB 05|700|0|0|0|0|0|0|0|0|0|0.907|0.868|0.035|0|0|
|GLB 10|576|0|0|0|0|0|0|0|0|0|0.942|0.905|0.035|0|0|
|GLB 24|789|1|1|1|0|0|0|0|0|0|0.924|0.881|0.114|0|0|
|GLB all|2978|1|4|4|0|0|0|0|0|0|0.921|0.867|0.118|0|0|
|SCF 02|913|0|3|5|0|0|0|0|0|0|0.717|0.601|0.633|0|0|
|SCF 05|700|0|0|0|0|0|0|0|0|0|0.724|0.613|0.517|0|0|
|SCF 10|576|0|0|0|0|0|0|0|0|0|0.836|0.753|0.251|0|0|
|SCF 24|789|1|8|5|0|0|0|0|0|0|0.748|0.626|0.511|0|0|
|SCF all|2978|1|11|10|0|0|0|0|0|0|0.746|0.618|0.633|0|0|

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
|`24-04-6-43`|scf|Curtain_PixelSkull → Curtain_PixelSkull|48.4% → 57.8%|0.22|0.595|
|`24-02-6-36`|scf|Curtain_PixelSkull → Curtain_PixelSkull|62.0% → 48.5%|0.37|0.639|
|`02-07-5-06`|scf|Curtain_Moonwake → Curtain_Moonwake|45.8% → 50.4%|0.18|0.677|
|`02-11-6-35`|scf|Curtain_Topsail → Curtain_Topsail|53.0% → 44.8%|0.24|0.686|
|`24-07-6-48`|scf|Curtain_StaticCrown → Curtain_StaticCrown|45.5% → 50.2%|0.11|0.695|
|`24-04-6-86`|scf|Curtain_PixelSkull → Curtain_PixelSkull|56.5% → 48.4%|0.25|0.696|

## Residual movement

- GLB: minimum IoU 0.697081 (`24-06-5-35`); largest centroid shift 0.1177 m (`02-05-6-23`); largest anchor shift 0.1998 m (`24-05-5-34`).
- SCF: minimum IoU 0.507414 (`05-07-6-37`); largest centroid shift 0.6329 m (`02-08-5-14`); largest anchor shift 0.1998 m (`24-05-5-34`).

[All comparisons](coverage.csv) · [Paired inputs and witnesses](repro.json) · [Registration](curtains.csv) · [All fire commands and breaches](../hits.json) · [Input SHA-256](../sha256.json)
[GLB live near → far → near uniform checks](../handoff.json)
[SCF2 live near → far → near index and repair checks](../native-handoff.json)
