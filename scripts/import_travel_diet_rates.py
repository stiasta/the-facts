#!/usr/bin/env python3
"""Import sourced Norwegian State foreign-travel meal allowance rates."""

from __future__ import annotations

import csv
from datetime import date
from html.parser import HTMLParser
import json
from pathlib import Path
import re
import unicodedata
from urllib.request import Request, urlopen


CATEGORY_ID = "no.travel.foreign-diet-rates"
PERIODS_URL = (
    "https://datahotellet.github.io/dataset-archive/"
    "datasets/statens-satser/utland/perioder/dataset.csv"
)
DATASET_URLS = {
    "fad/reise/utland": (
        "https://datahotellet.github.io/dataset-archive/"
        "datasets/fad/reise/utland/dataset.csv"
    ),
    "statens-satser/utland/2016": (
        "https://datahotellet.github.io/dataset-archive/"
        "datasets/statens-satser/utland/2016/dataset.csv"
    ),
    "statens-satser/utland/2018": (
        "https://datahotellet.github.io/dataset-archive/"
        "datasets/statens-satser/utland/2018/dataset.csv"
    ),
    "statens-satser/utland/2019": (
        "https://datahotellet.github.io/dataset-archive/"
        "datasets/statens-satser/utland/2019/dataset.csv"
    ),
}
PDF_DATASET_URLS = {
    2004: "https://www.regjeringen.no/globalassets/upload/kilde/fad/ret/2006/0005/ddd/pdfv/233413-utlandsregulativet2004_.pdf",
    2005: "https://www.regjeringen.no/globalassets/upload/kilde/fad/ret/2006/0005/ddd/pdfv/232912-pm_15_vedlegg.pdf",
    2009: "https://www.regjeringen.no/globalassets/upload/fad/vedlegg/lonns--og-personalpolitikk/utenlandssatser09_rev0709.pdf",
    2010: "https://www.regjeringen.no/globalassets/upload/fad/vedlegg/lonns--og-personalpolitikk/utenlandssatser_2010.pdf",
    2013: "https://www.regjeringen.no/globalassets/upload/fad/vedlegg/arbeidsgiverpol/utenlandsregulativet_2013.pdf",
    2014: "https://www.regjeringen.no/globalassets/upload/fad/vedlegg/arbeidsgiverpol/utenlandsregulativet_2014.pdf",
    2015: "https://www.regjeringen.no/contentassets/632501c621d3408e99c26a57f7e98a97/utenlandsregulativet_2015.pdf",
}
LOVDATA_URLS = {
    2002: "https://lovdata.no/xml/LTI/sf-20021212-1783.xml",
    2003: "https://lovdata.no/xml/LTI/sf-20031204-1477.xml",
}
LICENSES = {
    "fad/reise/utland": "NLOD 2.0",
    "statens-satser/utland/2016": "not-assessed",
    "statens-satser/utland/2018": "not-assessed",
    "statens-satser/utland/2019": "NLOD 2.0",
}
CITY_NAMES_2003 = {
    "amsterdam",
    "barcelona",
    "berlin",
    "brussel",
    "cape town",
    "düsseldorf",
    "genève",
    "hong kong",
    "istanbul",
    "london",
    "macau",
    "madrid",
    "milano",
    "moskva",
    "new york",
    "osaka",
    "paris",
    "roma",
    "são paulo",
    "seoul",
    "st. petersburg",
    "tokyo",
    "washington d.c",
    "zürich",
}


class TableParser(HTMLParser):
    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.table_depth = 0
        self.rows: list[list[str]] = []
        self.current_row: list[str] | None = None
        self.current_cell: list[str] | None = None

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        if tag == "table":
            self.table_depth += 1
        elif tag == "tr" and self.table_depth:
            self.current_row = []
        elif tag in ("td", "th") and self.current_row is not None:
            self.current_cell = []

    def handle_data(self, data: str) -> None:
        if self.current_cell is not None:
            self.current_cell.append(data)

    def handle_endtag(self, tag: str) -> None:
        if tag in ("td", "th") and self.current_cell is not None:
            self.current_row.append(" ".join("".join(self.current_cell).split()))
            self.current_cell = None
        elif tag == "tr" and self.current_row is not None:
            self.rows.append(self.current_row)
            self.current_row = None
        elif tag == "table" and self.table_depth:
            self.table_depth -= 1


def fetch_text(url: str) -> str:
    request = Request(url, headers={"User-Agent": "TheFacts fact importer"})
    with urlopen(request, timeout=30) as response:
        if response.status != 200:
            raise RuntimeError(f"Source returned HTTP {response.status}: {url}")
        return response.read().decode("utf-8-sig")


def parse_amount(value: str) -> int:
    normalized = re.sub(r"[\s.]", "", value)
    if not normalized.isdigit():
        raise ValueError(f"Expected a whole-NOK rate, got {value!r}")
    return int(normalized)


def clean_label(value: str) -> str:
    value = re.sub(r"\s*\((?:egen sats fra 1\. mars|ny)\)", "", value, flags=re.I)
    return re.sub(r"\s+", " ", value).strip()


def slug(value: str) -> str:
    normalized = unicodedata.normalize("NFKD", value)
    ascii_value = normalized.encode("ascii", "ignore").decode("ascii").lower()
    return re.sub(r"[^a-z0-9]+", "-", ascii_value).strip("-")


def make_record(
    *,
    year: int,
    world_region: str,
    country: str,
    city: str | None,
    valid_from: date,
    valid_to: date,
    cost: int,
    admin_source: str | None,
    source: dict[str, object],
) -> dict[str, object]:
    location = f"{country}: {city}" if city else country
    dimensions = {
        "year": str(year),
        "worldRegion": world_region,
        "country": country,
        "location": location,
    }
    if city:
        dimensions["city"] = city
    identity = "-".join(
        part
        for part in (
            str(year),
            slug(world_region),
            slug(country),
            slug(city) if city else "",
            valid_from.isoformat(),
        )
        if part
    )
    return {
        "id": f"foreign-diet-{identity}",
        "dimensions": dimensions,
        "validFrom": valid_from.isoformat(),
        "validTo": valid_to.isoformat(),
        "data": {
            "costAllowance": {"amount": cost, "currency": "NOK"},
            "administrativelySetFrom": admin_source,
        },
        "source": source,
    }


def yearly_segments(
    start: date,
    end: date,
) -> list[tuple[int, date, date]]:
    segments = []
    for year in range(start.year, end.year + 1):
        segment_start = max(start, date(year, 1, 1))
        segment_end = min(end, date(year, 12, 31))
        segments.append((year, segment_start, segment_end))
    return segments


def import_csv_datasets(verified_on: date) -> list[dict[str, object]]:
    periods = list(csv.DictReader(fetch_text(PERIODS_URL).splitlines(), delimiter=";"))
    period_map = {
        row["dataset"]: (date.fromisoformat(row["valid_from"]), date.fromisoformat(row["valid_to"]))
        for row in periods
    }
    if set(DATASET_URLS) - period_map.keys():
        raise ValueError("The period index is missing one or more expected datasets.")

    records: list[dict[str, object]] = []
    for dataset_id, url in DATASET_URLS.items():
        start, end = period_map[dataset_id]
        source = {
            "publisher": "datahotellet dataset archive",
            "url": url,
            "lastUpdated": None,
            "verifiedOn": verified_on.isoformat(),
            "licenseStatus": LICENSES[dataset_id],
        }
        rows = csv.DictReader(fetch_text(url).splitlines(), delimiter=";")
        for row in rows:
            cost_text = (row.get("kost") or "").strip()
            if not cost_text:
                continue
            country = row["land"].strip()
            city = (row.get("by") or "").strip() or None
            region = row["verdensdel"].strip()
            admin_source = (row.get("administrativt_satt") or "").strip() or None
            cost = parse_amount(cost_text)
            for year, segment_start, segment_end in yearly_segments(start, end):
                records.append(
                    make_record(
                        year=year,
                        world_region=region,
                        country=country,
                        city=city,
                        valid_from=segment_start,
                        valid_to=segment_end,
                        cost=cost,
                        admin_source=admin_source,
                        source=source,
                    )
                )
    return records


def extract_pdf_text(url: str) -> str:
    try:
        from pypdf import PdfReader
    except ImportError as error:
        raise RuntimeError("The PDF importer requires the pypdf package. Install it with 'py -m pip install pypdf'.") from error

    request = Request(url, headers={"User-Agent": "TheFacts fact importer"})
    with urlopen(request, timeout=30) as response:
        if response.status != 200:
            raise RuntimeError(f"Source returned HTTP {response.status}: {url}")
        from io import BytesIO
        reader = PdfReader(BytesIO(response.read()))
    return "\n".join((page.extract_text() or "") for page in reader.pages)


def parse_pdf_amount(value: str) -> int:
    digits = re.sub(r"\D", "", value)
    if not digits:
        raise ValueError(f"Expected a whole-NOK rate, got {value!r}")
    return int(digits)


def import_pdf_dataset(year: int, verified_on: date) -> list[dict[str, object]]:
    url = PDF_DATASET_URLS[year]
    text = extract_pdf_text(url)
    source = {
        "publisher": "Kommunal- og moderniseringsdepartementet",
        "url": url,
        "lastUpdated": None,
        "verifiedOn": verified_on.isoformat(),
        "licenseStatus": "not-assessed",
    }
    valid_from = date(year, 3, 1) if year == 2009 else date(year, 1, 1)
    valid_to = date(year, 12, 31)
    records: list[dict[str, object]] = []
    region = ""
    parent_country = ""

    with_kr = re.compile(r"^(.*?)\s+kr\s+([\d][\d\s]*?)\s+kr\s+([\d][\d\s]*?)\s*$", re.I)
    for raw_line in text.splitlines():
        line = re.sub(r"\s+", " ", raw_line).strip().replace("\uf02d", "-").replace("\uf0b7", "-")
        if not line:
            continue
        region_match = re.match(r"^(.+?):(?:\s|$)", line)
        if region_match:
            candidate = region_match.group(1).strip()
            if candidate and candidate not in {"Verdensdel", "Makssatser"}:
                region = candidate
        elif re.match(r"^(Europa|Afrika|Amerika|Asia|Australia og Oceania)\b", line, re.I) and not re.search(r"\d", line):
            region = re.match(r"^(Europa|Afrika|Amerika|Asia|Australia og Oceania)\b", line, re.I).group(1)
        if any(marker in line.lower() for marker in ("verdensdel", "vedlegg", "satser for", "gjeldende satser")):
            continue

        kr_match = with_kr.match(line)
        if kr_match:
            label = clean_label(kr_match.group(1).strip())
            night = parse_pdf_amount(kr_match.group(2))
            cost = parse_pdf_amount(kr_match.group(3))
        else:
            first_digit = re.search(r"\d", line)
            if not first_digit:
                continue
            label = clean_label(line[:first_digit.start()].strip())
            tail = re.sub(r"[^\d\s]", "", line[first_digit.start():]).strip()
            parts = tail.split()
            if len(parts) == 2:
                night, cost = int(parts[0]), int(parts[1])
            elif len(parts) >= 3:
                night = int(parts[-3] + parts[-2])
                cost = int(parts[-1])
            else:
                continue

        if not region or not label:
            continue
        city = None
        if line.startswith("-"):
            city = clean_label(label.lstrip("- ").strip())
            country = parent_country or label
        else:
            country = clean_label(label)
            parent_country = country

        records.append(
            make_record(
                year=year,
                world_region=region,
                country=country,
                city=city,
                valid_from=valid_from,
                valid_to=valid_to,
                cost=cost,
                admin_source=None,
                source=source,
            )
        )
    if len(records) < 100:
        raise ValueError(f"The {year} PDF looked incomplete: found only {len(records)} rate records.")
    return records


def import_lovdata_year(year: int, verified_on: date) -> list[dict[str, object]]:
    text = fetch_text(LOVDATA_URLS[year])
    section_start = text.find('id="kapittel-4"')
    if section_start < 0:
        raise ValueError(f"Could not find the rate appendix for {year}.")
    appendix_start = text.find("Vedlegg 1.", section_start)
    appendix_end = text.find("Vedlegg 2.", appendix_start)
    if appendix_start < 0 or appendix_end < 0:
        raise ValueError(f"Could not delimit the rate appendix for {year}.")

    parser = TableParser()
    parser.feed(text[section_start:appendix_end])
    if len(parser.rows) < 100:
        raise ValueError(f"The {year} rate table looked incomplete.")

    source = {
        "publisher": "Skattedirektoratet via Lovdata",
        "url": LOVDATA_URLS[year],
        "lastUpdated": None,
        "verifiedOn": verified_on.isoformat(),
        "licenseStatus": "not-assessed",
    }
    records: list[dict[str, object]] = []
    rate_aliases: dict[str, list[tuple[date, date, int]]] = {}
    region = ""
    current_country = ""

    for row in parser.rows:
        if not row or not row[0]:
            continue
        label = row[0].strip()
        lowered = label.casefold()
        if lowered.startswith("verdensdel/"):
            continue
        if label.endswith(":") and len(row) > 1 and not any(cell.strip() for cell in row[1:]):
            region = label[:-1].strip()
            continue
        if not region:
            continue

        reference_match = re.fullmatch(r"som for\s+(.+)", " ".join(row[1:]).strip(), re.I)
        if reference_match:
            country = clean_label(label.rstrip(":"))
            target = clean_label(reference_match.group(1))
            target_rates = rate_aliases.get(target.casefold())
            if not target_rates:
                raise ValueError(f"Unresolved rate reference {label!r} -> {target!r} in {year}.")
            for valid_from, valid_to, cost in target_rates:
                records.append(
                    make_record(
                        year=year,
                        world_region=region,
                        country=country,
                        city=None,
                        valid_from=valid_from,
                        valid_to=valid_to,
                        cost=cost,
                        admin_source=target,
                        source=source,
                    )
                )
            rate_aliases[country.casefold()] = target_rates
            continue

        if ":" in label and not label.endswith(":"):
            country_label, city_label = (part.strip() for part in label.split(":", 1))
            country = clean_label(country_label)
            city = clean_label(city_label)
        elif year == 2003 and clean_label(label).casefold() in CITY_NAMES_2003:
            if not current_country:
                raise ValueError(f"City {label!r} has no parent country in {year}.")
            country = current_country
            city = clean_label(label)
        else:
            country = clean_label(label.rstrip(":"))
            city = None
            current_country = country

        if year == 2002:
            if len(row) < 3 or not row[2].strip():
                continue
            rate_segments = [(date(year, 1, 1), date(year, 12, 31), parse_amount(row[2]))]
        else:
            if len(row) < 5 or not row[3].strip():
                continue
            start = date(year, 3, 1) if "fra 1. mars" in label.casefold() else date(year, 1, 1)
            original_rate = parse_amount(row[3])
            changed_text = row[4].strip()
            if changed_text:
                rate_segments = [
                    (start, date(year, 6, 30), original_rate),
                    (date(year, 7, 1), date(year, 12, 31), parse_amount(changed_text)),
                ]
            else:
                rate_segments = [(start, date(year, 12, 31), original_rate)]

        aliases = {country.casefold()} if not city else {city.casefold()}
        aliases.add(f"{country}: {city}".casefold() if city else country.casefold())
        rate_aliases.update({alias: rate_segments for alias in aliases})
        for valid_from, valid_to, cost in rate_segments:
            records.append(
                make_record(
                    year=year,
                    world_region=region,
                    country=country,
                    city=city,
                    valid_from=valid_from,
                    valid_to=valid_to,
                    cost=cost,
                    admin_source=None,
                    source=source,
                )
            )
    return records


def main() -> None:
    verified_on = date.today()
    records = import_lovdata_year(2002, verified_on)
    records.extend(import_lovdata_year(2003, verified_on))
    records.extend(import_csv_datasets(verified_on))
    for year in (2004, 2005, 2009, 2010, 2013, 2014, 2015):
        records.extend(import_pdf_dataset(year, verified_on))
    records.sort(
        key=lambda record: (
            record["validFrom"],
            record["dimensions"]["worldRegion"],
            record["dimensions"]["country"],
            record["dimensions"].get("city", ""),
        )
    )

    years = {record["dimensions"]["year"] for record in records}
    expected_years = {
        "2002",
        "2003",
        "2004",
        "2005",
        "2009",
        "2010",
        "2011",
        "2012",
        "2013",
        "2014",
        "2015",
        "2016",
        "2017",
        "2018",
        "2019",
    }
    if years != expected_years:
        raise ValueError(f"Unexpected year coverage: {sorted(years)}")
    if len(records) < 500:
        raise ValueError(f"Imported data looked incomplete: found only {len(records)} rate records.")

    dataset = {
        "schemaVersion": 1,
        "categoryId": CATEGORY_ID,
        "records": records,
    }
    repository_root = Path(__file__).resolve().parents[1]
    target = repository_root / "facts" / "no" / "travel" / "foreign-diet-rates.json"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(dataset, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(records)} rates across {len(years)} covered years to {target}")


if __name__ == "__main__":
    main()
