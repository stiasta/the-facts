# Fact data

Fact records include source URLs, verification dates, and source-specific license status. Some records remain marked `not-assessed`; their upstream reuse terms have not been verified.

Monetary measures are represented as `{ "amount": <number>, "currency": "<ISO 4217 code>" }`; nullable measures are `null` when unavailable.

The repository's PolyForm Noncommercial license applies to the MCP server code, not automatically to third-party source data. Do not redistribute or publish the fact files until their source terms have been checked.

The historical trinnskatt schedule is transcribed from Skatteetaten's annual rate pages for 2016–2026. Reuse terms for this source have not been assessed; do not assume the code license grants rights to redistribute the schedule.

The foreign-travel meal-rate records include the 2002 and 2003 Lovdata-published regulations, government PDFs covering 2004–2005 and 2009–2015, and archived government datasets covering 2016–2019. The 2011 and 2019 datasets identify NLOD 2.0; that license permits commercial reuse subject to its terms and cannot be replaced by this repository's PolyForm license. Reuse terms for the 2002–2005, 2009–2010, and 2013–2018 source schedules remain unassessed. The periods dataset is not a continuous history: 2006–2008 and other missing years have not been inferred.

The [archived Regjeringen.no index](https://web.archive.org/web/20170629204930/https://www.regjeringen.no/no/dokumenter/utenlandsregulativet/id438645/) links to schedules for 2004–2015. The 2006–2008 PDFs remain to be recovered and verified before import.
