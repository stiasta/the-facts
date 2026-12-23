# Fact Expansion Plan

## Goal

Expand The Facts as a curated, versioned library of Norwegian reference facts. Fetch source data into checked-in snapshots so queries work without a live upstream service. Prefer values with explicit effective dates and useful historical coverage; make every record source-backed and explicit about gaps and reuse terms.

## Current baseline

- `no.social-security.grunnbelop`: NAV's historical National Insurance basic amount (G), currently covering 1967 onward.
- `no.travel.foreign-diet-rates`: sourced foreign meal allowances for 2002–2005, 2009–2015, and 2016–2019. Coverage is intentionally incomplete.
- `no.tax.trinnskatt`: Skatteetaten's bracket-tax thresholds and rates for 2016–2026, including regional rate exceptions where published.

## Progress

- [x] Import trinnskatt by tax year from Skatteetaten's selectable historical rate pages.
- [ ] Complete the broader income-tax family with ordinary-income tax, National Insurance contribution rates, and historical toppskatt before 2016. These are separate schedules and must not be inferred from trinnskatt.
- [ ] Continue with the remaining P1 categories below, starting with VAT rates.

## Candidate fact families

| Priority | Proposed category | Primary source and acquisition route | Important scope or risk |
| --- | --- | --- | --- |
| P1 | Income-tax rates and thresholds | [Skatteetaten's trinnskatt history](https://www.skatteetaten.no/satser/trinnskatt/) is now imported for 2016–2026. Other components require the relevant [official rate pages](https://www.skatteetaten.no/en/rates/) and annual tax rules. | Trinnskatt is only one part of income tax. Ordinary-income tax, National Insurance contribution rates, and toppskatt before 2016 remain separate work. Preserve annual thresholds, rate type, income category, and regional exceptions; do not present this as a complete tax calculation. |
| P1 | VAT rates | [Norwegian Tax Administration VAT information](https://www.skatteetaten.no/en/business-and-organisation/vat-and-duties/vat/) and its [rates portal](https://www.skatteetaten.no/en/rates/); corroborate historic changes against the relevant law or official budget material. | Record each rate's effective interval and scope/category (standard, food, transport, etc.); one country-wide rate is misleading. |
| P1 | Child-benefit rates | [NAV child benefit](https://www.nav.no/barnetrygd/en), including ordinary and geographically scoped supplements. | Preserve effective dates, child/recipient categories, and location. Do not infer eligibility from rate records. |
| P1 | Domestic travel allowances | Current state travel agreements and historical schedules published by the responsible government authority (locate the signed agreements before importing). The existing foreign-rate importer is useful prior art. | Keep per-diem, mileage, accommodation, and meal deductions distinct. Preserve agreement, travel type, duration, and effective date; review reuse terms. |
| P1 | Fuel, alcohol, and tobacco excise duties | Norwegian Tax Administration [rates portal](https://www.skatteetaten.no/en/rates/) and official annual tax/budget schedules. | Separate datasets by product class and unit (litre, kg, item, energy content); retain exemptions where published and effective dates. |
| P1 | Government fees and charges | Official fee schedules from the issuing authority (for example passport/ID, court, registry, and permit fees); verify the responsible authority and historic schedule for each category. | Fees have clear change dates and broad historical lookup value, but are published by different agencies. Keep each fee type, service, applicant class, and effective period explicit. |
| P2 | Parental-benefit limits and rates | [NAV parental benefits](https://www.nav.no/foreldrepenger) and the existing G history for the linked cap. | Separate statutory caps, published rates, benefit-period choices, and effective dates. Do not calculate individual entitlements. |
| P2 | Minimum-pension and related social-security rates | [NAV old-age pension](https://www.nav.no/alderspensjon), NAV rate tables, and official rules. | Amounts depend on household status, age/cohort, residence/insurance period, and policy changes. Start with published standard rates and preserve qualifications. |
| P2 | Maximum kindergarten price and related national caps | Annual official government rate/maximum-price schedule; verify the authoritative publishing agency and historical series before import. | Distinguish national maximums from local charges, discounts, and means-tested rules. |
| P2 | Student grants, loans, and income thresholds | Annual rates and rules from the Norwegian State Educational Loan Fund (Lånekassen). | Separate grant/loan amounts, study period, student category, income/asset thresholds, and conversion conditions. Publish the published parameters, not individual award calculations. |
| P2 | Healthcare co-payment caps and regulated reimbursements | Helsenorge and Helfo annual rates and exemption-card limits. | Keep patient co-payments, annual caps, reimbursement rates, service codes, and effective dates distinct. Do not turn rate facts into medical or eligibility advice. |
| P2 | Statutory minimum pay in covered industries | Annual minimum rates and effective dates from the Norwegian Labour Inspection Authority and the regulations that extend collective agreements. | Norway has no general statutory minimum wage across all jobs. Only represent covered sectors and worker categories; verify historical agreement periods and scope carefully. |
| P2 | Statutory late-payment interest and collection fees | Official rate announcements and governing regulations from the responsible ministry/authority. | Rates can change more than once a year. Record exact effective dates and distinguish statutory interest from private lender rates and collection-company charges. |
| P2 | Vehicle taxes and ownership-related duties | Norwegian Tax Administration annual schedules and official vehicle-tax rules. | Model vehicle class, emissions/technical attributes, registration date, tax year, and effective interval. Avoid estimating a vehicle's tax without all required attributes. |
| P2 | Agricultural target prices and subsidy rates | Annual agreements and schedules from the Ministry of Agriculture and Food and the Norwegian Agriculture Agency (Landbruksdirektoratet). | Distinguish negotiated target prices, grant rates, product units, production category, and agreement year. Preserve geographic and eligibility conditions. |
| P2 | Fisheries quotas and regulatory limits | Annual regulations and quota tables from the Directorate of Fisheries and the Ministry of Trade, Industry and Fisheries. | These are species-, vessel-, area-, and season-specific limits, not general price facts. Import bounded official tables and preserve amendments and quota units. |
| P2 | Consumer price index | [Statistics Norway (SSB) Statbank API](https://www.ssb.no/en/api); identify and pin the CPI table through [Statbank](https://www.ssb.no/en/statbank/). SSB states that its content uses CC BY 4.0. | Store the published index, period, base year, and consumption group. Keep any derived inflation calculation distinct and document the comparison period and formula. |
| P2 | Housing allowance thresholds and rates | Annual rules and rates from the Norwegian State Housing Bank (Husbanken). | Rates depend on household size, income, housing costs, and municipality. Start with the published limits/tables and do not infer an individual's entitlement. |
| P2 | National rent and housing-cost indices | SSB Statbank tables and API. | Treat these as published historical statistical series, not individual property prices or current asking rents. Store geography, housing type, index base, and period. |
| P2 | Public procurement thresholds | Official threshold schedules and guidance from the Agency for Public and Financial Management (DFØ) and applicable regulations. | Thresholds vary by contract type, contracting authority, and legal regime; retain the exact interval and rules version. |
| P2 | Statutory public holidays | [Act relating to public holidays and holiday peace](https://lovdata.no/dokument/NL/lov/1995-02-24-12) and the [Act relating to 1 and 17 May](https://lovdata.no/dokument/NL/lov/1947-04-26-1). Generate dates from the rules and verify movable dates with tests. | Store the holiday name, date, legal basis, and jurisdiction. Do not conflate statutory holidays with school, bank, or employer closures. |
| P3 | Municipal water, wastewater, and waste fees | Annual fee schedules published by individual municipalities; SSB may provide comparable aggregated statistics. | Highly localized and not necessarily comparable. Begin with selected municipalities only, retaining the service, household/property assumptions, units, and source year. |
| P3 | Collective-agreement pay scales | Signed agreements and schedules from the relevant employer and worker organizations. | Broadly useful but numerous, amended on different dates, and often subject to reuse restrictions. Treat each agreement and worker group as a separate scoped dataset. |
| P3 | Toll charges | [AutoPASS rates and discounts](https://www.autopass.no/en/user/rates-and-discounts/) directs users to individual toll companies/projects. | Fragmented by toll project and conditions (vehicle, emissions, time, direction, discounts). Import only named projects with stable official sources and bounded historic coverage. |
| P3 | Ferry fares | [AutoPASS ferry information](https://www.autopass.no/en/user/ferries/) directs users to [AutoPASS for ferry](https://autopassferje.no/). | Fragmented by route/operator, vehicle class/dimensions, passenger count, and payment agreement. Start with explicitly named routes only. |
| Deferred | Exchange rates, interest rates, electricity prices, and weather observations | Official time-series APIs (for example [Norges Bank open data](https://www.norges-bank.no/en/topics/Statistics/open-data/) for exchange and interest rates). | These are valid historical datasets, but high-frequency updates and large time series are a different product scope. Add only if the project explicitly wants dated observations, not just effective-dated reference facts. |

## Delivery sequence

### 0. Keep the existing fact contract

For each new category, add a catalog entry and versioned JSON dataset using the existing schema. Each record should have a stable ID, dimensions for filters, `validFrom`/`validTo`, typed data, and a source with publisher, URL, verification date, and license status. Use the existing monetary `{ amount, currency }` representation where applicable.

Keep importer behavior strict: fail on unexpected source layouts, missing required values, invalid effective dates, duplicate IDs, and unexpectedly empty or incomplete downloads. Do not silently fill gaps, interpolate rates, or fall back to unrelated data.

### 1. Start with effective-dated reference schedules

The first tax subcategory, trinnskatt for 2016–2026, is imported. Next, implement VAT, child-benefit rates, domestic travel allowances, and excise duties. These are compact schedules with clear applicability and effective dates. Add government fees next where authoritative historical schedules can be located.

### 2. Add other official historical reference facts

Add parental-benefit parameters, pension minimum rates, kindergarten maximum prices, student-support rates, healthcare caps, covered-industry minimum pay, statutory late-payment interest, vehicle duties, agricultural and fisheries schedules, housing-support thresholds, rent indices, procurement thresholds, CPI, and statutory holidays. Confirm the exact table/legal source, units, scope, and historical coverage at implementation time. Treat collective agreements and municipal fees as separately scoped projects because their source count and reuse constraints are substantial.

For each schedule or series:

1. Select the precise official schedule and historical coverage.
2. Record source publication and effective dates separately.
3. Model rate dimensions and units before importing.
4. Verify all schedule changes against the issuing authority's source.
5. Assess reuse terms; keep `licenseStatus` as `not-assessed` until verified.

### 3. Treat observations and local transport pricing as separate scope

High-frequency exchange rates, interest rates, electricity prices, and weather observations can be added as explicitly dated historical records, but should not be required for the initial reference-facts scope. Prototype toll projects and ferry routes only as a separate effort: preserve operator/project identity and all published conditions, do not imply national coverage, and expand only if source access, maintenance, and reuse terms are viable.

### 4. Documentation and maintenance

Document category coverage, missing intervals, source limitations, licensing, and the exact command to rebuild each dataset. Add a review date or update cadence based on each publisher's release schedule. Importer runs should update checked-in snapshots; the app should serve those snapshots without requiring live upstream access. Never imply that an older rate remains current merely because it is the latest record stored.

## Validation and acceptance criteria

- Every catalog category resolves to a non-empty dataset with matching category ID.
- Every record has a valid effective interval, stable ID, dimensions consistent with declared filters, and source provenance.
- Monetary records follow the shared amount/currency schema; non-monetary rates carry explicit units.
- Tests cover representative values, boundaries/effective-date transitions, missing periods, and category-specific scope.
- Re-running an importer from unchanged sources produces semantically identical facts (excluding a deliberately updated verification date).
- Source terms and attribution requirements are reviewed and documented before marking a dataset reusable.
- Partial coverage, exclusions, and local/regional scope are visible in category descriptions and documentation.

## Source notes

- SSB states that its public APIs are open and that its content uses [CC BY 4.0](https://www.ssb.no/en/diverse/lisens). Keep attribution and review the current license notice when implementing.
- Norges Bank describes its exchange rates as indicative middle rates; consumers should not treat them as transaction quotes. Such observations are deferred unless historical time-series data is explicitly in scope.
- AutoPASS explicitly points toll users to individual companies for rates, so toll pricing is not a single centralized national dataset.
- NAV, tax schedules, government agreements, legal texts, and operator tariffs require source-specific reuse review. Do not infer that a public webpage grants unrestricted redistribution.
