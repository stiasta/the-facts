#!/usr/bin/env python3
"""Import historical Norwegian bracket-tax (trinnskatt) schedules."""

from __future__ import annotations

from datetime import date
from html.parser import HTMLParser
import json
from pathlib import Path
import re
from urllib.request import Request, urlopen


SOURCE_URL = "https://www.skatteetaten.no/satser/trinnskatt/"
CATEGORY_ID = "no.tax.trinnskatt"
USER_AGENT = "TheFacts data importer"


class TextParser(HTMLParser):
    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.parts: list[str] = []

    def handle_data(self, data: str) -> None:
        self.parts.append(data)


def fetch_page(url: str) -> str:
    request = Request(url, headers={"User-Agent": USER_AGENT})
    with urlopen(request, timeout=30) as response:
        if response.status != 200:
            raise RuntimeError(f"Skatteetaten returned HTTP {response.status}: {url}")
        return response.read().decode("utf-8")


def page_text(page: str) -> str:
    parser = TextParser()
    parser.feed(page)
    return " ".join(" ".join(parser.parts).replace("\xa0", " ").split())


def available_years(page: str) -> list[int]:
    options = re.findall(
        r'<option\b[^>]*\bvalue=["\'](\d{4})["\'][^>]*>',
        page,
        flags=re.IGNORECASE,
    )
    years = sorted({int(year) for year in options})
    if not years or years[0] != 2016 or years != list(range(years[0], years[-1] + 1)):
        raise ValueError(f"Unexpected tax-year coverage in Skatteetaten selector: {years}")
    return years


def parse_amount(value: str) -> int:
    digits = re.sub(r"\s", "", value)
    if not digits.isdigit():
        raise ValueError(f"Expected whole-NOK threshold, got {value!r}")
    return int(digits)


def parse_rate(value: str) -> float:
    return float(value.replace(",", "."))


def parse_year(year: int, verified_on: str) -> list[dict[str, object]]:
    url = f"{SOURCE_URL}?year={year}"
    text = page_text(fetch_page(url))
    brackets: list[dict[str, object]] = []
    range_pattern = re.compile(
        r"Trinn\s+(\d+)\s+Inntekten\s+mellom\s+"
        r"(\d[\d ]*?)\s*[–−-]\s*(\d[\d ]*?)\s+kroner\s+"
        r"([\d]+(?:,[\d]+)?)\s*%\s*trinnskatt",
        re.IGNORECASE,
    )
    open_pattern = re.compile(
        r"Trinn\s+(\d+)\s+Inntekten\s+(over|fra\s+og\s+med)\s+"
        r"(\d[\d ]*?)\s+kroner\s+([\d]+(?:,[\d]+)?)\s*%\s*trinnskatt",
        re.IGNORECASE,
    )

    for match in range_pattern.finditer(text):
        tier, lower, upper, rate = match.groups()
        brackets.append(
            {
                "tier": int(tier),
                "incomeFromNok": parse_amount(lower),
                "incomeToNok": parse_amount(upper),
                "incomeRangeQualifier": "between",
                "ratePercent": parse_rate(rate),
            }
        )

    for match in open_pattern.finditer(text):
        tier, bound_type, lower, rate = match.groups()
        brackets.append(
            {
                "tier": int(tier),
                "incomeFromNok": parse_amount(lower),
                "incomeToNok": None,
                "incomeRangeQualifier": (
                    "from-and-including"
                    if bound_type.casefold().startswith("fra")
                    else "over"
                ),
                "ratePercent": parse_rate(rate),
            }
        )

    brackets.sort(key=lambda bracket: bracket["tier"])
    expected_count = 4 if year < 2022 else 5
    expected_tiers = list(range(1, expected_count + 1))
    if [bracket["tier"] for bracket in brackets] != expected_tiers:
        raise ValueError(
            f"Unexpected bracket rows for {year}: "
            f"{[bracket['tier'] for bracket in brackets]}"
        )

    regional_rate = re.search(
        r"bosatte\s+i\s+(.+?)\s+([\d]+(?:,[\d]+)?)\s*(?:%|prosent)",
        text,
        re.IGNORECASE,
    )
    if regional_rate:
        brackets[2]["regionalException"] = regional_rate.group(1).strip(" .,*")
        brackets[2]["regionalRatePercent"] = parse_rate(regional_rate.group(2))

    records: list[dict[str, object]] = []
    for bracket in brackets:
        tier = bracket.pop("tier")
        data: dict[str, object] = {
            "incomeFromNok": bracket["incomeFromNok"],
            "incomeToNok": bracket["incomeToNok"],
            "incomeRangeQualifier": bracket["incomeRangeQualifier"],
            "ratePercent": bracket["ratePercent"],
            "regionalException": bracket.get("regionalException"),
            "regionalRatePercent": bracket.get("regionalRatePercent"),
        }
        records.append(
            {
                "id": f"trinnskatt-{year}-tier-{tier}",
                "dimensions": {"year": str(year), "tier": str(tier)},
                "validFrom": date(year, 1, 1).isoformat(),
                "validTo": date(year, 12, 31).isoformat(),
                "data": data,
                "source": {
                    "publisher": "Skatteetaten",
                    "url": f"{SOURCE_URL}?year={year}",
                    "lastUpdated": None,
                    "verifiedOn": verified_on,
                    "licenseStatus": "not-assessed",
                },
            }
        )
    return records


def main() -> None:
    selector_page = fetch_page(SOURCE_URL)
    years = available_years(selector_page)
    verified_on = date.today().isoformat()
    records = [
        record
        for year in years
        for record in parse_year(year, verified_on)
    ]

    dataset = {
        "schemaVersion": 1,
        "categoryId": CATEGORY_ID,
        "records": records,
    }
    repository_root = Path(__file__).resolve().parents[1]
    target = repository_root / "facts" / "no" / "tax" / "trinnskatt.json"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(dataset, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(records)} bracket rates for {years[0]}–{years[-1]} to {target}")


if __name__ == "__main__":
    main()
