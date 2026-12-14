# City stations

- **Date:** 2026-11-18
- **Status:** Implemented 2026-11-18; see the addenda. `Data.Ghcnm` was run once with the city rule. The recency
  change (second addendum) hasn't been run yet. The display order of the names was reversed on 2026-12-14 (last
  addendum): the station leads, the city follows in brackets.
- **Author:** Patrick (with Claude)
- **Scope:** `ClimateExplorer.Data.Ghcnm` (station selection, location names, GeoNames extract),
  `ClimateExplorer.Core` (new `CityStationSelector`; `Location.StationName` and titles), `ClimateExplorer.WebApi`
  (station names in the data sources panel), `ClimateExplorer.Web.Client` (About page credit)
- **Builds on:** [Station selection and map density](2026-11-12-01-station-selection-and-map-density-plan.md),
  in particular its isolation rule addendum
- **Branch context:** written on `development`

## Question

Geelong, Wollongong and Bendigo still have no location. Every station in those towns fails the 60
complete years rule, and the isolation rule doesn't bring them back, because each has a shipped location
within 75 km. These are places people search for.

Instead of asking "is this station far from others?", ask "does this city have a station?". Match stations to
a list of cities with their populations. Where a city has no location nearby and a decent station near its
centre, add that station and name it after the city.

## Method

- Cities: GeoNames `cities15000.zip` (every place of 15,000 or more people), downloaded 2026-11-18.
  34,247 rows: 11,578 of 50,000 or more and 5,871 of 100,000 or more, after dropping suburbs (below).
- Stations: the GHCNm file the last plan used (`ghcnm.tavg.v4.0.1.20261110.qcf`), with complete years,
  complete years in the last 30, and last year with any value per station.
- Kept stations: the shipped `MetaData` (5,422 GHCNm stations, plus the BOM locations and Central England
  from HadObs). The script splits the GHCNm stations into those the spacing step kept (60 or more complete
  years, or in a country with fewer than 5 of those, standing in for the country top-up) and those the
  isolation rule added. Then it re-runs isolation on its own. It adds 1,480 stations against 1,482 shipped,
  so the split is close.
- The script, the GeoNames download and the results are in the session scratchpad, not the repo.

## Findings

### The three towns

The nearest shipped location to each town's centre:

| City | Population (GeoNames) | Nearest | 2nd |
|---|---|---|---|
| Geelong | 282,809 | Laverton, 48 km | Melbourne, 65 km |
| Wollongong | 280,153 | Nowra, 67 km | Sydney, 69 km |
| Bendigo | 103,034 | Maryborough, 59 km | Echuca, 79 km |

Laverton is Melbourne's station, but it's 48 km from Geelong, so a "nothing within 50 km" test would still
block Geelong. 30 km works for all three.

Each town has a station near its centre that is still reporting:

| City | Station | From centre | Complete years | Complete years, last 30 |
|---|---|---|---|---|
| Geelong | Avalon Airport | 16.7 km | 27 | 27 |
| Wollongong | Bellambi AWS | 6.9 km | 21 | 21 |
| Bendigo | Bendigo Airport | 4.6 km | 32 | 29 |

The importer's existing rules turn down the two poorer candidates:

- Port Kembla Signal Station (Wollongong, 6.2 km) has 23 complete years, all of them old. It has data in only
  2 of the last 30 years, so it fails "10 complete years in the last 30". Without that rule, it would have
  been picked over Bellambi.
- Grovedale (Geelong Airport, 8.5 km) closed in 2011, so it fails "a value in the last 10 years".

### Measure from the city, not the station

The isolation rule measures from the candidate station. Avalon is 17 km from Geelong but 31 km from
Laverton, so it's blocked even though Geelong itself has nothing within 48 km. Measuring from the city centre
asks the right question: does this city have a location?

## Proposal

### Cities

Use GeoNames `cities15000`. Keep a filtered extract in the repo, so runs can be repeated and names don't
change because GeoNames changed:

- `ClimateExplorer.Data.Ghcnm/MetaData/geonames-cities.tsv`: cities of 50,000 or more, about 11,600 rows,
  about 0.5 MB.
- Columns: GeoNames ID, ASCII name, latitude, longitude, country code, population.
- Drop suburbs and other non-city places: feature codes `PPLX` (section of a populated place), `PPLH`, `PPLQ`
  and `PPLW` (historical, abandoned, destroyed). `PPLX` alone is 417 of the 100,000+ rows.
- If the file is missing, the importer downloads `cities15000.zip`, filters it and writes it. Delete it to
  refresh, as with `GhcnIdToLocationIds.json`. Note the date and licence in `MetaData/readme.txt`.

### The rule

No new year rules. A candidate passes the importer's existing ones:

- `minimumCompleteYearsInRecentPeriod` (10) complete years in the last `recentPeriodYears` (30), from
  `GetCompleteYearsInRecentPeriod`. This is the spacing step's recent-completeness rule, and it implies the
  isolation rule's 10 complete years (`isolatedMinimumCompleteYears`).
- A monthly value in the last `isolatedRecentYears` (10), from `GetLastYearWithAnyValue`, as for isolation.

In population order, largest first, for each city of **50,000 or more**:

1. **Covered?** If a kept location in the same country (a pre-existing one, one spacing kept, or one this rule
   has already added) is within **30 km of the city centre**, skip the city.
2. **Candidates:** stations in the same country, within **25 km of the city centre**, that aren't already
   kept and:
   - pass the two rules above
   - have no kept station within **10 km** of them (the spacing floor, the radius `GetSpacingRadiusKm` gives a
     120-year record)
   - aren't nearer the centre of a bigger city (of 50,000 or more) than this one
3. **Pick:** the importer's usual order: last run's stations first, then score, then ID.
4. The picked station is kept, so it covers smaller cities within 30 km of it.

Same country throughout, as for spacing: people look for a station in their own country. Without that,
Tijuana got Chula Vista (a US station, 17 km away).

The 10 km floor: a city can be more than 30 km from a kept station while its candidate, up to 25 km from the
centre on the near side, is as close as 5 km to it. Then the kept station, with the better record, already
serves the area, and another station isn't wanted just because the test now starts from the city centre. In the
simulation no pick was within 10 km of a pre-existing or spaced station. Two were within 10 km of another
city's pick, and the floor drops them.

The bigger-city test stops a station being named after the wrong place. Without it, Boca Raton got Fort
Lauderdale Executive Airport, which is in Fort Lauderdale (Fort Lauderdale already has a location). A stricter
test, "this city is the station's nearest city", also cost Johannesburg: its airport is nearer the centre of
Kempton Park, which GeoNames lists as a separate city.

### Order of rules

1. Filters and country top-up (unchanged)
2. Spacing (unchanged)
3. **City rule (new)**, seeded with the pre-existing locations and the spaced stations
4. Isolation, now seeded with the city stations too, so it doesn't add a second station next to one
5. `RemoveDuplicateLocations` over all three sets

### Names

A city station's location is shown as the city, then the station in brackets: **"Geelong (Avalon Airport)"**.
The city is what people search for, and the station says where the data comes from.

- `Location.Name` is the city: "Geelong". So the URL is `/location/geelong`, and the compact titles stay short.
- New `Location.StationName` (nullable): "Avalon Airport". Set only for city locations. Every other location
  is still named after its station, so it doesn't need one.
- The titles add the station when there is one:

  | Title | Used for | Geelong |
  |---|---|---|
  | `FullTitle` | search (location box and Locations page), map tooltip, page title, exports | Geelong (Avalon Airport), Australia |
  | `DisplayTitle` | dashboard heading, chart titles | Geelong (Avalon Airport), Australia, or `AU` past 30 characters, as now |
  | `CodeTitle`, `Name` | the dashboard's compact and minimal headings | Geelong, AU and Geelong |

  Search is a case-insensitive "contains" on `FullTitle`, prefix matches first, so "Geelong" and "Avalon" both
  find it.
- `StationName` is the GHCN name formatted the way the importer formats location names today (underscores to
  spaces, title case). GHCN names are cut at 30 characters and use abbreviations, so some read oddly
  ("Bellambi Aws", "Dar Es Salaam Airpo"), as station-named locations do today.
- `Stations_ghcnm_adjusted.json` doesn't change: `ASN00087113` is still `AVALON_AIRPORT`. `RemoveDuplicateLocations`
  and the GHCNd and precipitation importers read the station's name, so nothing changes for them.
- The data sources panel (`LocationDataSetMetadataSidePanel` → `AboutDataDetails`) already has a **Stations**
  table: station ID, station name, start and end dates, and a link to NOAA. It reads from
  `Stations_ghcnm_adjusted.json`, so Geelong's shows `ASN00087113` and `AVALON_AIRPORT` with no change. Format
  upper-case names there too (in `DataSetMetadataBuilder`), so it reads "Avalon Airport" for every GHCN location.
- The importer logs each match: city, population, station ID and name, distance from the centre.

Details:

- Use GeoNames' **ASCII name** ("Montreal", "Brasilia", "Muenster"). No location name has a non-ASCII
  character today, and neither `UrlReadyName` nor search ignores accents. 115 of the picks have accents in
  their proper name.
- The location keeps the **station's coordinates**. The data comes from there, and distances to nearby
  locations stay true. The median station is 5.8 km from its city centre, and 112 are more than 15 km away
  (Avalon is one), so the marker can sit off the town. Most of those are the city's airport. A few are named
  after a smaller nearby town ("Edmond (Guthrie Muni Ap)", 23 km away); the bracket makes that visible.
- 17 city names clash with an existing location's URL name (for example Hamilton, Wellington, Windsor,
  Kingston), and 3 repeat within the set (Hamilton, Gaya and Cordoba, each in two countries). As today,
  `/location-by-path` takes the first match, and the other is reachable from the map or by GUID.
- 343 stations the isolation rule added are renamed to their city. If that data has been deployed, their name
  URLs change; GUID links still work. Accepted.

### Credit

GeoNames is CC BY 4.0. Add it to the About page's data sources, with a line saying that some locations are
named after the nearest city from GeoNames.

## Results

Simulated as above. "Already shipped" means a station the isolation rule added and which now gets a city name;
"new" means not shipped today. "Net" is the change in GHCNm locations after the isolation rule re-runs (1,480
today).

| Cities of | Get a station | Already shipped | New | Isolation then adds | Net |
|---|---|---|---|---|---|
| ≥ 100K | 410 | 265 | 145 | 1,194 | +124 |
| **≥ 50K (chosen)** | **609** | **343** | **266** | **1,103** | **+232** |

Going down to 50,000 doesn't take anything from the bigger cities: the cities of 100,000 or more get the same
stations either way, and about 200 cities of 50,000–100,000 are added. New stations rise from 145 to 266, but
the net change in locations is +232, because the isolation rule then adds fewer.

Chosen row:

- Most added: US 73, Brazil 57, India 47, Mexico 44, Algeria 36, Russia 34, Canada 31, Turkey 25. Examples:
  Karachi (Jinnah Intl), Johannesburg (Johannesburg Intl), Rio de Janeiro (Galeão), Santiago (Quinta Normal),
  Toronto (Toronto City), Dubai (Dubai Intl). Of the 50,000–100,000 cities, Australia gets Bunbury.
- **Cost.** About 232 more GHCNd archives, roughly +50–60 MB (about 0.23 MB each today). `/location` grows by
  about 18 KB compressed (about 75 bytes per location, plus `StationName` on the city locations).

The other figures in this plan (names, distances, clashes) are from the run without the 10 km floor, which
had 2 more picks.

### What it doesn't fix

2,950 cities of 100,000 or more still have no location: no GHCNm station passes the rules within 25 km. Most
are where GHCNm has few live stations:

| Country | Cities ≥ 100K | With no station near |
|---|---|---|
| China | 692 | 498 |
| India | 526 | 375 |
| Brazil | 346 | 189 |
| Nigeria | 112 | 108 |
| Pakistan | 134 | 104 |
| Philippines | 147 | 89 |
| UK | 104 | 66 |

The largest include Shenzhen, Istanbul, Lagos, Taipei, Hong Kong and Baghdad. Filling these would need another
source, which is a separate question.

The UK is a GHCNm gap, not a selection one. HadObs gives one UK location, Central England (HadCET). The other
24 are GHCNm stations. GHCNm has 186 UK stations, but 101 last reported in the 2010s and only 27 have a value
since 2016. 24 of those 27 are already shipped. Of the other three, GHCNm's own Central England series is a
duplicate of the HadObs one, and Foula and Mildenhall have too few complete years (11 and 9). So the city rule
can't add UK cities. A UK source would be a separate plan. One option is the Met Office historic station data:
about 37 stations, monthly, some of them in cities GHCNm misses (for example Sheffield, Bradford and Cardiff;
to be checked).

## Decisions

- **Renames:** accepted (see Names).
- **Close stations:** the 10 km floor (see The rule).
- **Showing the station:** in brackets after the city in the titles, not as a separate line on the dashboard.

## Implementation

1. **GeoNames extract.** In `ClimateExplorer.Data.Ghcnm`: create `MetaData/geonames-cities.tsv` if missing
   (download, filter, write), and add it as a content item in the `.csproj`. Add a note to `readme.txt`.
2. **`CityStationSelector`** in `ClimateExplorer.Core`, next to `StationSpacingSelector`: takes cities (largest
   first), seeds, candidates in priority order, a group key (country), the covered and candidate radii, and the
   floor. It returns (city, station) pairs.
3. **Tests** in `ClimateExplorer.Core.UnitTests/CityStationSelectorTests.cs`:
   - a covered city is skipped
   - a candidate beyond the candidate radius isn't picked
   - a candidate within 10 km of a kept station isn't picked
   - a picked station covers a smaller city near it
   - Geelong's case: kept station 48 km from the city and 31 km from the candidate, candidate 17 km from the
     city → added
   - a station in another country doesn't cover a city and isn't picked for it
   - a station nearer a bigger city's centre isn't picked for the smaller city
4. **`Location`** in `ClimateExplorer.Core`: add `StationName`, and use it in `FullTitle` and `DisplayTitle`.
   Tests for both titles, with and without a station name, including the 30-character country fallback.
5. **`Program.cs`**: load cities of 50,000 or more, filter candidates with the existing
   `completeYearsInRecentPeriod` and `lastYearsWithAnyValue` lookups, run the selector between spacing and
   isolation, and seed isolation with the result. For those locations, set `Name` to the city and `StationName`
   to the station. New constants for the population threshold and the radii only.
6. **Station names** in `ClimateExplorer.WebApi/DataSetMetadata/DataSetMetadataBuilder.cs`: format upper-case
   names. A test in `ClimateExplorer.WebApi.UnitTests`.
7. **About page**: GeoNames credit.
8. **Run**: as for the isolation rule. `Data.Ghcnm` (twice if new IDs are added), then
   `Data.Ghcnm.Precipitation`, `Data.Ghcnd` and `DataPipeline`, then rebuild the WebApi location cache.

## Summary

Adds a city rule between spacing and isolation. For each city of 50,000 or more (GeoNames) with no location
within 30 km in the same country, it keeps the best station within 25 km of the centre that passes the
importer's existing recency rules (10 complete years in the last 30, a value in the last 10), has no kept station
within 10 km and isn't nearer a bigger city. The location is shown as the city with the station in brackets,
"Geelong (Avalon Airport)", and the URL uses the city. Geelong, Wollongong (Bellambi AWS) and Bendigo (Bendigo
Airport) come back, along with 606 other cities, about 232 more locations overall.

### Change size

**Projects:** `ClimateExplorer.Data.Ghcnm`, `ClimateExplorer.Core`, `ClimateExplorer.Core.UnitTests`,
`ClimateExplorer.WebApi`, `ClimateExplorer.WebApi.UnitTests`, `ClimateExplorer.Web.Client`.

Not changed: `ClimateExplorer.Data.Ghcnd`, `ClimateExplorer.Data.Ghcnm.Precipitation`, `ClimateExplorer.DataPipeline`
(they read the station list as now). The Web.Client components that show titles don't change; they read
`FullTitle`, `DisplayTitle` and `CodeTitle` as now.

| Area | Added | Changed | Removed |
|---|---|---|---|
| `Data.Ghcnm`: `Program.cs`, `.csproj`, `readme.txt` | | 3 files, ~80 | |
| `Data.Ghcnm`: GeoNames extract (data) | 1 file, ~11,600 rows | | |
| `Core`: `CityStationSelector` | 1 file, +110 | | |
| `Core`: `Location` | | 1 file, ~20 | |
| `Core.UnitTests`: `CityStationSelectorTests` | 1 file, +170 | | |
| `Core.UnitTests`: `LocationTitleTests` | 1 file, +50 | | |
| `WebApi`: `DataSetMetadataBuilder` | | 1 file, ~15 | |
| `WebApi.UnitTests` | | 1 file, ~30 | |
| `Web.Client`: About page | | 1 file, ~5 | |
| **Total (code)** | **3 files, +330** | **7 files, ~150** | |

Re-running the importers also regenerates `Locations_ghcnm_adjusted.json`, `Stations_ghcnm_adjusted.json`,
`DataFileMapping_ghcnm_adjusted.json` and the GHCNd archives, as for any selection change.

## Addendum — implementation notes (2026-11-18)

Implemented as planned, with these details and deviations.

**Core**

- `CityStationSelector.Select` (new) takes the cities, seeds, candidates in priority order, a country-code and a
  coordinates function, and the three radii. It returns `CityStation<T>` records (city, station, distance from the
  centre in km). It sorts the cities largest first itself. A 1° latitude check skips most distance calculations.
- `City` (new record in `Model`): name, country code, coordinates, population.
- `Location.StationName` (new, nullable) and `Location.NameWithStation` ("Geelong (Avalon Airport)"), used by
  `FullTitle` and `DisplayTitle`. `CodeTitle` and `UrlReadyName` still use `Name` only.
- `Station.ToDisplayName` (new): underscores to spaces, and title case when the name has no lower-case letter.
  The importer and `DataSetMetadataBuilder` share it. The importer used `CurrentCulture` title case before and
  now uses invariant. Every GHCNm name is upper case, so existing location names don't change.
  - **Follow-up (PR #807 review):** title casing keeps known abbreviations in capitals (`AWS`, `AP`, `CS`, `RAAF`,
    `AFB`, Roman numerals and so on; the initials in `StationAbbreviations`) and compass offsets ("Dallas 7 NE", "Troy 3N"). It also
    capitalises after "Mc" ("McKinley Park") and after a one-letter prefix and apostrophe ("O'Neill", "M'Sila"). 670
    of the 5,524 names in the station metadata files change. Casing doesn't change `UrlReadyName`, which lower-cases.
    GHCNm gives "CHICAGO_OHARE" with no apostrophe, so it stays "Ohare"; adding one would move its URL.
  - **Follow-up:** `StationAbbreviations` also lists shortened words that stay title case ("Intl", "Rgnl", "Muni").
    The location dashboard's title tooltip ends with what each abbreviation in the name stands for
    (`AbbreviationTooltip`). The meanings are compiled into the client; there's no API call. Matching ignores case, so
    names written before the initials list ("Bellambi Aws") are explained too. 746 of 5,501 locations get one.
  - `Locations_ghcnm_adjusted.json` was updated in place rather than by rerunning the importer: each location's
    station name was recomputed from `Stations_ghcnm_adjusted.json` through the data file mapping. 600 `Name` and 63
    `StationName` values changed; city names were left alone.

**Importer (`ClimateExplorer.Data.Ghcnm`)**

- `GeoNamesCities` (new) reads `MetaData/geonames-cities.tsv`. If the file is missing, it downloads
  `cities15000.zip`, filters it and writes both the `bin` copy and the project copy.
- **Deviation:** the source, date, licence, filter and refresh steps are recorded as `#` comment lines at the
  top of the extract, not in `MetaData/readme.txt`. That file is NOAA's GHCN-M readme.
- The committed extract (11,578 cities, 0.5 MB) was written from the 2026-11-18 download by a script that applies
  the same filter and format as `GeoNamesCities`.
- New constants: `cityMinimumPopulation` (50,000), `cityCoveredRadiusKm` (30), `cityCandidateRadiusKm` (25) and
  `spacingFloorKm` (10). `GetSpacingRadiusKm` now uses `spacingFloorKm` for its 120-year radius, so the floor is
  defined once.
- City candidates use the existing `completeYearsInRecentPeriod` and `lastYearsWithAnyValue` lookups, and are
  ordered last run's stations first, then score, then ID. Isolation is seeded with, and excludes, the spaced and
  city stations. `RemoveDuplicateLocations` runs over all three sets.
- Each match is logged with the city, population, station and distance.

**Web**

- `DataSetMetadataBuilder` formats station names with `Station.ToDisplayName`. This applies to every
  station-backed dataset, so BOM names change too ("KALUMBURU MISSION" → "Kalumburu Mission").
- About page: a GeoNames section after the data sources list, with the CC BY 4.0 credit.
- The `/location` endpoint returns full `Location` objects, so `StationName` reaches the client with no other
  change.

**Tests**

- `CityStationSelectorTests` (9 tests):
  - covered city
  - candidate radius
  - 10 km floor
  - priority order
  - a pick covering a smaller city, and largest first
  - Geelong, with real coordinates
  - other country
  - nearer a bigger city
  - nearer a smaller city (Johannesburg)
- `LocationTitleTests` (12 test methods): the title properties, `UrlReadyName` and `ToDisplayName`.
- `DataSetMetadataBuilderTests`: one new test (`BuildAsync_UpperCaseStationName_ReturnsTitleCaseWithSpaces`).
- The solution builds with no warnings. Passing: `Core.UnitTests` 326, `WebApi.UnitTests` 225, `Web.UnitTests` 535.

**To run:** `Data.Ghcnm` (twice if new IDs are added), then `Data.Ghcnm.Precipitation`, `Data.Ghcnd` and
`DataPipeline`, then rebuild the WebApi location cache.

**First run (commit `850f87806`).** 5,422 → 5,650 stations: 278 added, 50 removed. 744 locations are named after
a city, among them Geelong (Avalon Airport), Wollongong (Bellambi AWS) and Bendigo (Bendigo Airport). The plan's 609
came from a rougher simulation, which estimated the spaced set from the shipped files. The re-implementation in
the next addendum reproduces the 744.

All 50 removals were isolation stations that a new city station now blocks, because isolation is seeded with
the city stations:

- 12 were within 30 km of the new station, which usually has better recent data for the same place: Thunder Bay,
  Saskatoon, Kingston, Phuket.
- 38 were 34–74 km away.
- 5 were swaps: the old station dropped, and a neighbour on the far side came in.

Looking at those swaps showed that the recency rules let in stations that had stopped. Falcon Dam has no complete
year since 2015 and no value since 2017, and Sharcovschina has no complete year since 2015. That led to the change
below.

## Addendum — one recency rule (2026-11-18)

**Principle.** The site tracks warming this century, so recent data matters more than total record length. Only
complete years are usable: one missing month voids a year (`IsValidYear`). Ten recent years each missing a month
are as good as no station. Two complete recent years and nothing else are two years of usable data. Gaps of whole
years are fine, so a long record that restarted recently is better than a short complete one. Fewer rules are
better.

**Rule.** Every route into the station list uses the same recency rule: at least
`minimumCompleteYearsInRecentPeriod` (now **2**) complete years in the last `recentPeriodYears` (now **10**).

- **Spacing:** replaces "last complete year within 10 years" and "10 complete years in the last 30". It still
  needs 60 complete years for the anomaly.
- **City rule:** replaces "10 complete years in the last 30" and "a value in the last 10 years".
- **Isolation:** replaces "a value in the last 10 years". It keeps 10 complete years.
- **Country top-up:** replaces "last complete year within 10 years". It keeps 10 complete years.

The two short-record minimums (isolation and top-up) are now one constant, `shortRecordMinimumCompleteYears`
(10). `GetLastYearWithAnyValue` and `HasAnyValue` are gone. The 2 is a judgement, not a measured threshold.

**GHCNm has no "closed" flag.** The `.inv` file holds only ID, coordinates, elevation and name. A station that
stops is simply missing from later data. Two checks against NOAA's other products:

- **Johannesburg Intl (`SFM00068368`):** GHCN-Daily and ISD/GSOD (hourly reports) all end on 2020-05-27.
  NOAA's ISD station list still has it under the old ICAO code FAJS (OR Tambo is FAOR), ending on that date.
- **Riyadh OBS (`SA000040438`):** ISD lists it as King Salman Air Base (the old airport). Its data ends on
  2022-02-28.

South Africa still sends monthly data for 50 GHCNm stations. So these are stations that stopped, not countries
that report late.

Separately, ISD and GSOD end on 2025-08-24 for every station checked. That's a NOAA-side stop that doesn't affect
GHCNm.

**Simulation.** A re-implementation of `Program.cs` reproduces the first run exactly (the same 5,650 station
IDs). With the new rule:

| Complete years in the last 10 | Stations | Cities ≥ 100K with a location |
|---|---|---|
| Rules of the first run | 5,650 | 2,927 |
| ≥ 1 | 5,554 | 2,926 |
| **≥ 2 (chosen), with the top-up on the same rule** | **5,388** | **2,875** |
| ≥ 3 | 5,282 | 2,871 |
| ≥ 5 | 4,881 | 2,738 |

Before the top-up change, the ≥ 1, ≥ 3 and ≥ 5 rows were run, and ≥ 2 gave 5,410 stations and 2,894 cities.

Chosen row, against the first run:

- 405 stations removed, 143 added.
- 767 city locations. Geelong, Wollongong and Bendigo stay. So does Johannesburg (Johannesburg Intl has complete
  years in 2016 and 2018).
- The removals include every station with no complete year in 2016–25 (222 in the first run's set), so Falcon
  Dam, Sharcovschina and Shimla go.
- Cities that lose their location are mostly where GHCNm has nothing recent and complete: Riyadh, Salvador,
  Recife, Makkah.
- King Khaled Intl now comes in through isolation. It's Riyadh's current station, but at 30.2 km from the centre
  it's just outside the 25 km candidate radius, so it keeps its own name.

**Checks:** `Data.Ghcnm` builds with no warnings. The rule is in `Program.cs` top-level code and has no unit test.

## Addendum — full run validated (2026-11-18)

All steps were run (commits `b6872f4f6` to `115f1a4a9`: GHCNm, precipitation and GHCNd, DataPipeline,
CachingTool).

**Matches the simulation and the rules.**

- 5,388 stations, the same IDs as the simulation, and 767 city locations with the same names.
- Every station has at least 2 complete years in 2016–25. The 34 with fewer than 10 complete years in total are
  all city stations, which have no record-length minimum.
- Every city location is within 25 km of a GeoNames city of 50,000 or more with that name. Names are all ASCII.
- Locations, stations and the four GHCN data file mappings agree. No mapping points at an unknown location or an
  unselected station.
- GHCNm adjusted and unadjusted: 5,388 CSVs each in `SourceData` and in `Datasets/GHCNm.zip`. Precipitation:
  4,735. No files are left from removed stations.
- Location cache: 5,501 locations (5,388 GHCNm, 112 BOM, Central England), 767 with `StationName`. 3,421 have a
  warming anomaly (3,484 before the plan) and 3,916 a trend score (3,953).
- The solution builds. Core 326, WebApi 225 and Web 535 tests pass.

**GHCNd: 176 stations without daily data.** (An earlier version of this note blamed transient 404s; that was
wrong.)

- 5,212 of 5,388 stations have a GHCNd archive (5,223 of 5,422 before this plan, so no regression).
- 27 aren't in GHCNd (404). The downloader works: the other 149 CSVs were downloaded on 2026-11-12.
- The 149 fail `HasSufficientData`: no year with more than 300 days of both TMAX and TMIN, and none with more
  than 300 days of PRCP. Most are SYNOP airport stations whose daily record is mainly TAVG, e.g. Seoul City
  (best year 246 days of TMAX and TMIN, but 70 years with 300+ days of TAVG). 116 have at least one year with
  300+ days of TAVG; 88 have ten or more. The importer doesn't keep TAVG.

**URL names.** In 17 cases a city location shares its URL name with another location that's found first, so
`/location/<name>` goes to the other one.

- Mostly harmless: `sydney` goes to Australia's BOM Sydney before Sydney, Nova Scotia.
- Some point to the wrong place for most people: `wellington` goes to a US station before Wellington NZ, and
  `hamilton` and `kingston` go to US stations before the Canadian cities.
- The map and GUID links reach all of them. Possible follow-up.

## Addendum — station first in the names shown (2026-12-14)

The titles now lead with the station and put the city in brackets: **"Avalon Airport (Geelong), Australia"**,
reversing "Showing the station" under Decisions. Once phones showed the compact title (PR #812, which picks the
longest title that fits), Geelong's dashboard heading read "Geelong, AU", which names no station at all.

- **Why:** every other location (about 4,700) is named after its station, as weather services name observations. A
  city-named heading was the odd one out, and it hid where the data comes from: Avalon Airport is more than 15 km
  from central Geelong.
- **Display only.** `Location.Name` stays the city, so URLs (`/location/geelong`), saved links and the data files
  don't change, and the importer wasn't re-run.
- New `GeographicalEntity.DisplayName`: the name for a region; for a location, `StationName` when there is one, else
  `Name`. Not serialized. `NameWithStation` is replaced by `Location.DisplayNameWithCity` ("Avalon Airport
  (Geelong)").
- **No repeated city.** When the station's name already holds the city's as a whole word, the bracket is left
  out: "Surat", not "Surat (Surat)", and "Dubai Intl", not "Dubai Intl (Dubai)". That's 408 of the 767 city
  locations (283 with the same name, 125 more that contain it). Whole words only, so "Salem (Sale)" would keep it.

  | Title | Geelong before | Geelong now |
  |---|---|---|
  | `FullTitle` | Geelong (Avalon Airport), Australia | Avalon Airport (Geelong), Australia |
  | `DisplayTitle` | Geelong (Avalon Airport), AU | Avalon Airport (Geelong), AU |
  | `CodeTitle` | Geelong, AU | Avalon Airport, AU |
  | Minimal heading (`DisplayName`) | Geelong | Avalon Airport |

- The rest of the web client shows `DisplayName` wherever it showed `Name`: the dashboard's info panels and
  tooltips, side panel titles, climate stripes, chart series labels, the Locations table (and its sort), the
  nearby-locations buttons, and download file names. Notifications built from a dataset's `GeographicalEntity`
  still show the city: the API sends it as a plain `GeographicalEntity`, without `StationName`.
- **Search:** still a "contains" on `FullTitle`, so "Geelong" and "Avalon" both find it. A match at the start of a
  bracketed name now ranks with the prefix matches, so "Geel" still puts Avalon Airport (Geelong) near the top.
- **Trade-off accepted:** GHCN station names are cut at 30 characters and abbreviated, and the city name had hidden
  some of them; a few headings now read like "Guthrie Muni AP".
