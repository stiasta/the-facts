#!/usr/bin/env python3
"""Import the historical Norwegian National Insurance basic amount from NAV."""

from __future__ import annotations

from datetime import date, timedelta
from html.parser import HTMLParser
import json
from pathlib import Path
import re
from urllib.request import Request, urlopen


SOURCE_URL = "https://www.nav.no/grunnbelopet"
CATEGORY_ID = "no.social-security.grunnbelop"
MONTHS = {
    "januar": 1,
    "februar": 2,
    "mars": 3,
    "april": 4,
    "mai": 5,
    "juni": 6,
    "juli": 7,
    "august": 8,
    "september": 9,
    "oktober": 10,
    "november": 11,
    "desember": 12,
}


class TableParser(HTMLParser):
    def __init__(self) -> None:
        super().__init__(convert_charrefs=True)
        self.tables: list[list[list[str]]] = []
        self.table_stack: list[int] = []
        self.current_row: list[str] | None = None
        self.current_cell: list[str] | None = None
        self.text_parts: list[str] = []

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        if tag == "table":
            self.tables.append([])
            self.table_stack.append(len(self.tables) - 1)
        elif tag == "tr" and self.table_stack:
            self.current_row = []
        elif tag in ("td", "th") and self.current_row is not None:
            self.current_cell = []

    def handle_data(self, data: str) -> None:
        self.text_parts.append(data)
        if self.current_cell is not None:
            self.current_cell.append(data)

    def handle_endtag(self, tag: str) -> None:
        if tag in ("td", "th") and self.current_cell is not None:
            self.current_row.append(" ".join("".join(self.current_cell).split()))
            self.current_cell = None
        elif tag == "tr" and self.current_row is not None:
            self.tables[self.table_stack[-1]].append(self.current_row)
            self.current_row = None
        elif tag == "table" and self.table_stack:
            self.table_stack.pop()


def parse_date(value: str) -> date:
    numeric = re.fullmatch(r"(\d{1,2})\.(\d{1,2})\.(\d{4})", value)
    if numeric:
        day, month, year = map(int, numeric.groups())
        return date(year, month, day)

    textual = re.fullmatch(r"(\d{1,2})\.\s+([a-zæøå]+)\s+(\d{4})", value.lower())
    if textual:
        day_text, month_name, year_text = textual.groups()
        if month_name not in MONTHS:
            raise ValueError(f"Unknown Norwegian month in date: {value!r}")
        return date(int(year_text), MONTHS[month_name], int(day_text))

    raise ValueError(f"Unrecognized NAV date: {value!r}")


def parse_amount(value: str | None) -> int | None:
    if not value or not value.strip():
        return None
    digits = re.sub(r"\D", "", value)
    return int(digits) if digits else None


def money(amount: int | None) -> dict[str, int | str] | None:
    if amount is None:
        return None
    return {"amount": amount, "currency": "NOK"}


def parse_factor(value: str | None) -> float | None:
    if not value or not value.strip():
        return None
    normalized = "".join(value.split()).replace(",", ".")
    return float(normalized)


def fetch_page() -> str:
    request = Request(SOURCE_URL, headers={"User-Agent": "TheFacts data importer"})
    with urlopen(request, timeout=30) as response:
        if response.status != 200:
            raise RuntimeError(f"NAV returned HTTP {response.status}")
        return response.read().decode("utf-8")


def extract_records(page: str) -> tuple[list[dict[str, object]], date]:
    parser = TableParser()
    parser.feed(page)
    by_date: dict[date, dict[str, object]] = {}

    for table in parser.tables:
        values = {row[0]: row[1] for row in table if len(row) >= 2}
        if "Dato og år" not in values or "Grunnbeløpet (G)" not in values:
            continue

        valid_from = parse_date(values["Dato og år"])
        if valid_from in by_date:
            raise ValueError(f"NAV page contains duplicate effective date {valid_from}")
        amount = parse_amount(values["Grunnbeløpet (G)"])
        if amount is None:
            raise ValueError(f"NAV page has no G amount for {valid_from}")

        by_date[valid_from] = {
            "id": f"no-g-{valid_from.isoformat()}",
            "dimensions": {"year": str(valid_from.year)},
            "validFrom": valid_from.isoformat(),
            "validTo": None,
            "data": {
                "grunnbelop": money(amount),
                "annualAverage": money(parse_amount(values.get("Gjennomsnitt per år"))),
                "monthly": money(parse_amount(values.get("Grunnbeløp per måned"))),
                "adjustmentFactor": parse_factor(values.get("Omregningsfaktor")),
            },
        }

    effective_dates = sorted(by_date)
    if len(effective_dates) < 70 or effective_dates[0] != date(1967, 1, 1):
        raise ValueError(
            "NAV history looked incomplete: expected at least 70 entries starting on 1967-01-01; "
            f"found {len(effective_dates)} starting on {effective_dates[0] if effective_dates else 'none'}."
        )

    for index, valid_from in enumerate(effective_dates[:-1]):
        next_valid_from = effective_dates[index + 1]
        by_date[valid_from]["validTo"] = (next_valid_from - timedelta(days=1)).isoformat()

    page_text = " ".join(" ".join(parser.text_parts).split())
    updated = re.search(r"Oppdatert\s+(\d{1,2}\.\d{1,2}\.\d{4})", page_text)
    if not updated:
        raise ValueError("Could not find NAV page's last-updated date.")
    source_last_updated = parse_date(updated.group(1))

    return [by_date[item] for item in effective_dates], source_last_updated


def main() -> None:
    page = fetch_page()
    records, source_last_updated = extract_records(page)
    verified_on = date.today().isoformat()
    for record in records:
        record["source"] = {
            "publisher": "NAV",
            "url": SOURCE_URL,
            "lastUpdated": source_last_updated.isoformat(),
            "verifiedOn": verified_on,
            "licenseStatus": "not-assessed",
        }

    dataset = {
        "schemaVersion": 1,
        "categoryId": CATEGORY_ID,
        "records": records,
    }
    repository_root = Path(__file__).resolve().parents[1]
    target = repository_root / "facts" / "no" / "social-security" / "grunnbelop.json"
    target.write_text(json.dumps(dataset, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(records)} G records ({records[0]['validFrom']} through {records[-1]['validFrom']}) to {target}")


if __name__ == "__main__":
    main()
