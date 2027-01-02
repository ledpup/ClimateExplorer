# Why some BOM stations have no FTP daily table

- **Date:** 2027-01-02
- **Author:** ledpup (with Claude)
- **Related:** `cdoStationIds` in [Program.cs](../../ClimateExplorer.Data.Bom/Program.cs);
  [BOM on-request refresh via anonymous FTP](../design/2026-10-21-03-bom-ftp-daily-refresh-plan.md)

## Summary

`ClimateExplorer.Data.Bom` updates most stations from BOM's daily tables on its anonymous FTP server. The ten in
`cdoStationIds` come from Climate Data Online (CDO) instead. Nine have no current FTP table, because the tables appear to
cover only automatic weather stations (AWS) and most of the nine are manually observed. The tenth, Kalumburu, has a
table, but with days missing that CDO has.

## Cause

The tables are in `ftp://ftp.bom.gov.au/anon/gen/clim_data/IDCKWCDEA0/tables`. `IDCKWCDEA0` is BOM's daily
evapotranspiration product, not a general set of daily observations. Calculating evapotranspiration takes humidity, wind
and solar radiation as well as temperature. We only use the temperature, rain and solar columns.

BOM's live observations feed labels each station `AWS` or `Non-AWS`. Compared with the product's station list on
2027-01-02:

| Type in live feed | In the evapotranspiration list | Not in it |
|---|---|---|
| AWS | 521 | 151 |
| Non-AWS | 0 | 122 |

Two more stations are in the evapotranspiration list but not in the live feed: 009021 (Perth Airport M.O.) and 030161
(Richmond Airport Comparison).

The AWS-only rule is inferred from this comparison. BOM's web pages about the product refuse automated requests, so it
hasn't been checked against BOM's own description.

## Stations

| Station | Why it comes from CDO | AWS of the same town on FTP |
|---|---|---|
| 001019 Kalumburu | Has a current table, but with days missing (see below) | It is an AWS itself |
| 010092 Merredin | No table. Not in the live feed; probably manually observed | None |
| 018044 Kyancutta Town | No table. Non-AWS | 018233 Kyancutta (from June 2026) |
| 026026 Robe | No table. Non-AWS | 026105 Robe Airfield |
| 034084 Charters Towers Airport Comparison | No table. Non-AWS | 034101 Charters Towers Airport (from July 2025) |
| 036007 Barcaldine Post Office | No table. Non-AWS | None |
| 038003 Boulia Airport | No table. Non-AWS | None |
| 056242 Inverell (Raglan St) | No table. Non-AWS | 056018 Inverell Research Centre |
| 080023 Kerang | No table. Non-AWS | 080132 Kerang Airport (from July 2025) |
| 085072 East Sale | Not in the live feed. Its `vic/east_sale` tables stop in March 2018 | 085314 East Sale Airport |

The AWS in the last column can't replace the station. The unadjusted station has to be the ACORN-SAT primary site, so
that unadjusted and adjusted data line up. If a later ACORN-SAT release moves a primary site to one of them, the old
station can come off the list.

### Kalumburu

Updating Kalumburu from FTP for April to December 2026 left out days that CDO has:

| Series | Days in CDO but not FTP |
|---|---|
| Maximum temperature | 16 |
| Minimum temperature | 10 |
| Rainfall | 15 |
| Solar radiation | 0 |

Its tables for April 2009 and February 2022 are also missing from the FTP server.

## Checking again

1. Look for the station number in `stations_db.txt`, in the `tables` folder above. It lists the stations the product
   covers.
2. Look for the station's `bom-id` in the live observations files,
   `ftp://ftp.bom.gov.au/anon/gen/fwo/ID[x]60920.xml`, where `[x]` is D (NT), N, Q, S, T, V or W. The `type` attribute is
   `AWS` or `Non-AWS`.
3. Check that the station's folder has recent months. A folder can exist but be out of date, as East Sale's is.
