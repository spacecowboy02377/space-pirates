# Static tear parity

2978 hits scored independently on two clients. Full tape: 2978 sail hits / 8748 triggers. UV grid 240, 20 named curtains.

|Client / hull|Hits|Anchor X flips|Centroid X flips|Majority flips|60% opposite|75% opposite|Panel swaps|No through cut|Zero overlap¹|IoU < .50|Median IoU|5th pct|Max shift m|Swap fails|All fails|
|:--|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|
|GLB 02|913|28|37|46|4|0|1|0|1|176|0.643|0.391|4.217|6|179|
|GLB 05|700|0|0|0|0|0|3|0|3|106|0.684|0.353|4.895|3|106|
|GLB 10|576|0|0|0|0|0|0|0|0|4|0.849|0.615|1.050|0|4|
|GLB 24|789|39|41|39|6|0|0|0|0|64|0.680|0.459|1.296|6|66|
|GLB all|2978|67|78|85|10|0|4|0|4|350|0.701|0.418|4.895|15|355|
|SCF 02|913|0|5|3|0|0|0|0|0|43|0.668|0.505|0.676|0|43|
|SCF 05|700|0|0|0|0|0|0|0|0|31|0.679|0.513|1.022|0|31|
|SCF 10|576|0|0|0|0|0|0|0|0|1|0.766|0.641|0.258|0|1|
|SCF 24|789|1|6|6|0|0|0|0|0|18|0.697|0.548|0.463|0|18|
|SCF all|2978|1|11|9|0|0|0|0|0|93|0.697|0.537|1.022|0|93|

¹ Both cuts exist; no common removed area at registered addresses. Counts overlap. See Tests/FarTears/README.md for gate and methods.

## Witnesses

|Case|Client|Near → far|Port area near → far|Shift m|IoU|
|:--|:--|:--|--:|--:|--:|
|`05-02-5-67`|glb|Curtain_Razor → Curtain_Jib|0.0% → 0.0%|3.97|0.000|
|`05-05-5-13`|glb|Curtain_Razor → Curtain_Jib|0.0% → 0.0%|4.68|0.000|
|`05-10-5-56`|glb|Curtain_Jib → Curtain_Razor|0.0% → 0.0%|4.90|0.000|
|`02-07-6-58`|glb|Curtain_Topsail → Curtain_Moonwake|0.0% → 1.0%|3.72|0.004|
|`24-04-6-55`|glb|Curtain_PixelSkull → Curtain_PixelSkull|24.3% → 64.0%|1.03|0.404|
|`24-00-6-43`|glb|Curtain_PixelSkull → Curtain_PixelSkull|36.4% → 74.5%|0.77|0.408|
|`24-11-6-44`|scf|Curtain_PixelSkull → Curtain_PixelSkull|53.7% → 36.7%|0.35|0.317|
|`24-04-6-43`|scf|Curtain_PixelSkull → Curtain_PixelSkull|45.9% → 63.1%|0.37|0.389|
|`02-04-5-77`|scf|Curtain_Topsail → Curtain_Topsail|41.1% → 50.9%|0.29|0.506|
|`24-05-6-54`|scf|Curtain_PixelSkull → Curtain_PixelSkull|57.0% → 49.7%|0.11|0.581|
|`02-11-5-27`|scf|Curtain_Royals → Curtain_Royals|43.8% → 54.4%|0.20|0.638|
|`24-02-5-35`|scf|Curtain_Violet → Curtain_Violet|51.0% → 48.3%|0.22|0.646|

[All comparisons](coverage.csv) · [Paired inputs and witnesses](repro.json) · [Registration](curtains.csv) · [All fire commands and breaches](../hits.json) · [Input SHA-256](../sha256.json)
[GLB live near → far → near uniform checks](../handoff.json)
