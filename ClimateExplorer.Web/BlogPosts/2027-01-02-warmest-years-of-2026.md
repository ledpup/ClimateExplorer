---
layout: single
title: "2026: the warmest year on record at 34 Australian locations"
date: 2027-01-02 15:00:00 +1100
categories: datasets
---
ClimateExplorer now has 2026 data for most of its Bureau of Meteorology (BOM) locations. For 34 of them, 2026 was the warmest year on record.

## Loading 2026

[ACORN-SAT 2.7](https://climateexplorer.net/blog/acorn-sat-2.7), BOM's adjusted temperature dataset, ends in 2025. To fill in 2026, we used BOM's unadjusted daily observations, but only where ACORN-SAT's 2025 figures already matched them. The next ACORN-SAT release will replace these figures.

Of the 112 ACORN-SAT locations:

- **102** now have 2026 observations. The other 10 didn't qualify; [Bathurst](https://climateexplorer.net/location/bathurst) and [Moruya Heads](https://climateexplorer.net/location/moruya-heads), for example, have stopped reporting.
- **82** have a complete enough year to compare with earlier ones. The other 20 have too many gaps.

Locations outside Australia haven't been updated yet.

## The warmest years

All 82 locations were warmer than their own long-term average. For 34 locations, 2026 was the warmest year. In 8 locations it was the second warmest and third warmest in 5.

[Gunnedah](https://climateexplorer.net/location/gunnedah) broke its record by the most, 0.65°C. It was also 1.12°C warmer than in 2025, the biggest rise from one year to the next. [Hobart](https://climateexplorer.net/location/hobart) beat its previous record by more than 0.4°C, in a record of 108 complete years. These are the ten largest margins:

| # | Location | 2026 mean (°C) | Previous record (°C) | Margin (°C) |
| --- | --- | --- | --- | --- |
| 1 | [Gunnedah](https://climateexplorer.net/location/gunnedah) | 20.50 | 19.85 (2024) | 0.65 |
| 2 | [Wagga Wagga](https://climateexplorer.net/location/wagga-wagga) | 17.60 | 17.11 (2009) | 0.49 |
| 3 | [Cape Bruny](https://climateexplorer.net/location/cape-bruny) | 13.62 | 13.19 (2016) | 0.43 |
| 4 | [Hobart](https://climateexplorer.net/location/hobart) | 14.42 | 13.99 (2016) | 0.43 |
| 5 | [Laverton](https://climateexplorer.net/location/laverton) | 16.28 | 15.86 (2024) | 0.42 |
| 6 | [Point Perpendicular](https://climateexplorer.net/location/point-perpendicular) | 18.47 | 18.07 (2025) | 0.40 |
| 7 | [Nuriootpa](https://climateexplorer.net/location/nuriootpa) | 16.53 | 16.13 (2024) | 0.40 |
| 8 | [Richmond (NSW)](https://climateexplorer.net/location/richmond-(nsw)) | 19.17 | 18.79 (2024) | 0.38 |
| 9 | [Snowtown](https://climateexplorer.net/location/snowtown) | 17.54 | 17.17 (2007) | 0.37 |
| 10 | [Larapuna (Eddystone Point)](https://climateexplorer.net/location/larapuna-(eddystone-point)) | 15.28 | 14.92 (1988) | 0.36 |

The other 24 were:

- **New South Wales:** [Bourke](https://climateexplorer.net/location/bourke), [Cabramurra](https://climateexplorer.net/location/cabramurra), [Cobar](https://climateexplorer.net/location/cobar), [Coffs Harbour](https://climateexplorer.net/location/coffs-harbour), [Deniliquin](https://climateexplorer.net/location/deniliquin), [Nowra](https://climateexplorer.net/location/nowra), [Port Macquarie](https://climateexplorer.net/location/port-macquarie), [Sydney](https://climateexplorer.net/location/sydney), [Walgett](https://climateexplorer.net/location/walgett), [West Wyalong](https://climateexplorer.net/location/west-wyalong) and [Wilcannia](https://climateexplorer.net/location/wilcannia)
- **Victoria:** [Cape Otway](https://climateexplorer.net/location/cape-otway), [Gabo Island](https://climateexplorer.net/location/gabo-island), [Melbourne](https://climateexplorer.net/location/melbourne), [Mildura](https://climateexplorer.net/location/mildura), [Nhill](https://climateexplorer.net/location/nhill), [Orbost](https://climateexplorer.net/location/orbost) and [Sale](https://climateexplorer.net/location/sale)
- **South Australia:** [Adelaide](https://climateexplorer.net/location/adelaide) and [Mount Gambier](https://climateexplorer.net/location/mount-gambier)
- **Tasmania:** [Grove](https://climateexplorer.net/location/grove) and [Launceston Airport](https://climateexplorer.net/location/launceston-airport)
- **Queensland:** [Birdsville](https://climateexplorer.net/location/birdsville) and [Thargomindah](https://climateexplorer.net/location/thargomindah)

Some of these were close: [Sydney](https://climateexplorer.net/location/sydney)'s margin was 0.05°C. [West Wyalong](https://climateexplorer.net/location/west-wyalong) comes with a caveat. Its 2019 is left out because of a gap in July, and was probably warmer than 2026.

There were no records in Western Australia or the Northern Territory. [Canberra](https://climateexplorer.net/location/canberra) and [Brisbane](https://climateexplorer.net/location/brisbane-airport) had their second-warmest year, [Perth](https://climateexplorer.net/location/perth-airport) its fifth and [Darwin](https://climateexplorer.net/location/darwin) its eighth.

## One year, two answers

[Canberra](https://climateexplorer.net/location/canberra)'s climate stripe said 2026 averaged 14.7°C, 1.9°C above average. Its Recent Observations tile said 14.8°C, 2.1°C above average. There were two main reasons:

- **Missing days.** Canberra has no mean temperature for nine days of 2026, six of them in June and August. The tile averaged the days it had, so losing cold days made the year look warmer. The stripe averages the year in 14-day blocks, so a missing winter day is mostly made up for by the days around it.
- **Different years in the average.** The stripe leaves out any year with a large gap in one place. The tile only looked at the total number of days, so it included six more years from the 1920s and 1930s, most of them cool. It also left the year being shown out of the average.

Calendar year tiles now use the stripe's method, and both say 14.7°C and 1.9°C above average. Canberra wasn't a special case: the two anomalies for 2026 differed at 57 of the 82 locations. Tiles for days, months, seasons and the year to date haven't changed.

## Warming anomalies

The warming anomaly compares the last 30 years with the first half of the record. Of the 90 locations that already had one, it rose at 61, fell at 8 and didn't change at 21. The average rise was small, about 0.03°C. [Charleville](https://climateexplorer.net/location/charleville)'s rose the most, from 1.50°C to 1.59°C. [Horn Island](https://climateexplorer.net/location/horn-island) and [Scone](https://climateexplorer.net/location/scone) now have the 60 complete years needed to get one.

[Canberra](https://climateexplorer.net/location/canberra)'s went from 1.47°C to 1.54°C, so it still shows as 1.5°C.

## Trends

One year doesn't change a long trend much. All 102 locations with a trend since 1961 had a statistically significant warming trend before the update, and still do. The average went from 0.208°C to 0.213°C per decade.

The 30-year trends moved more, and three changed significance:

- **[Giles](https://climateexplorer.net/location/giles)** (0.25°C to 0.35°C per decade) and **[Burketown](https://climateexplorer.net/location/burketown)** (0.13°C to 0.17°C) now have significant trends.
- **[Launceston Airport](https://climateexplorer.net/location/launceston-airport)** (0.13°C to 0.12°C) no longer does, despite its warmest year.

Launceston's result looks odd, but it comes from the other end of the window. The last 30 complete years used to start with 1996, a cold year. Now they start with 1997, which was 0.9°C warmer, and a warmer start makes a flatter trend. The same thing happened in [Canberra](https://climateexplorer.net/location/canberra) and [Hobart](https://climateexplorer.net/location/hobart). It's one reason the trend score uses the trend since 1961.

## Trend scores

The [trend score](https://climateexplorer.net/blog/trend-score-equal-steps) changed at 15 of the 102 scored locations, always by one step:

- **Up:** [Adelaide](https://climateexplorer.net/location/adelaide), [Birdsville](https://climateexplorer.net/location/birdsville), [Canberra](https://climateexplorer.net/location/canberra), [Ceduna](https://climateexplorer.net/location/ceduna), [Esperance](https://climateexplorer.net/location/esperance), [Forrest](https://climateexplorer.net/location/forrest), [Gabo Island](https://climateexplorer.net/location/gabo-island), [Giles](https://climateexplorer.net/location/giles), [Gunnedah](https://climateexplorer.net/location/gunnedah), [Mildura](https://climateexplorer.net/location/mildura), [Orbost](https://climateexplorer.net/location/orbost), [Port Lincoln](https://climateexplorer.net/location/port-lincoln), [Scone](https://climateexplorer.net/location/scone) and [Thargomindah](https://climateexplorer.net/location/thargomindah)
- **Down:** [Kalumburu](https://climateexplorer.net/location/kalumburu)

Canberra went from 4 to 5. [Hobart](https://climateexplorer.net/location/hobart) stayed at 1: its warmest year raised its trend since 1961 only from 0.155°C to 0.164°C per decade.