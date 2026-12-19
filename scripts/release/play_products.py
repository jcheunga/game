#!/usr/bin/env python3
"""Create or update the shop's one-time products on Google Play.

Reads data/shop_products.json (IDs and US prices) and the Play name and
description fields in docs/store/LISTING.md, and for each product writes a consumable one-time
product through the Android Publisher API (monetization.onetimeproducts):

  * Play converts the USD price into every region's local price (convertRegionPrices),
  * the product is created or updated with allowMissing=true,
  * its purchase option is then activated so it can be bought.

Running it again updates the titles, descriptions and prices in place.

Needs the play-purchases service account key (the same JSON the server uses) and
that account invited in Play Console with "Manage store presence" (and for the
server, "View financial data" and "Manage orders"). The app must already exist in
Play Console with a build uploaded that declares the BILLING permission.

  python3 scripts/release/play_products.py --dry-run
  python3 scripts/release/play_products.py --key server/secrets/google-play-service-account.json
  python3 scripts/release/play_products.py --key ... --only gold_pouch,starter_kit
"""
import argparse
import base64
import json
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from decimal import Decimal
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PRODUCTS = ROOT / "data" / "shop_products.json"
LISTING = ROOT / "docs" / "store" / "LISTING.md"
API = "https://androidpublisher.googleapis.com/androidpublisher/v3/applications"
SCOPE = "https://www.googleapis.com/auth/androidpublisher"
TITLE_MAX = 55
DESCRIPTION_MAX = 200


def listing_fields():
    """The `<!-- field: name -->` blocks of LISTING.md: each field's ```text block."""
    import re
    fields = {}
    pattern = re.compile(r"<!-- field: ([\w.-]+).*?-->.*?```text\n(.*?)\n```", re.S)
    for name, text in pattern.findall(LISTING.read_text()):
        fields[name] = text.strip()
    return fields


def money(currency, amount):
    amount = Decimal(str(amount))
    units = int(amount)
    nanos = int((amount - units) * 1_000_000_000)
    return {"currencyCode": currency, "units": str(units), "nanos": nanos}


def purchase_option_id(product_id):
    # Lowercase letters, digits and hyphens only.
    return product_id.lower().replace("_", "-")


def access_token(key_path):
    from cryptography.hazmat.primitives import hashes, serialization
    from cryptography.hazmat.primitives.asymmetric import padding

    key = json.loads(Path(key_path).read_text())
    now = int(time.time())
    b64 = lambda raw: base64.urlsafe_b64encode(raw).rstrip(b"=")
    header = b64(json.dumps({"alg": "RS256", "typ": "JWT"}).encode())
    claims = b64(json.dumps({
        "iss": key["client_email"], "scope": SCOPE, "aud": key["token_uri"],
        "iat": now, "exp": now + 3600,
    }).encode())
    signer = serialization.load_pem_private_key(key["private_key"].encode(), password=None)
    signature = b64(signer.sign(header + b"." + claims, padding.PKCS1v15(), hashes.SHA256()))
    body = urllib.parse.urlencode({
        "grant_type": "urn:ietf:params:oauth:grant-type:jwt-bearer",
        "assertion": (header + b"." + claims + b"." + signature).decode(),
    }).encode()
    with urllib.request.urlopen(urllib.request.Request(key["token_uri"], data=body)) as response:
        return json.load(response)["access_token"]


def call(token, method, url, body=None):
    request = urllib.request.Request(
        url, method=method, data=None if body is None else json.dumps(body).encode(),
        headers={"Authorization": f"Bearer {token}", "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request) as response:
            return json.load(response)
    except urllib.error.HTTPError as error:
        detail = error.read().decode(errors="replace")
        raise SystemExit(f"{method} {url}\n  HTTP {error.code}: {detail}") from None


def product_body(package, product, prices, fields):
    key = f"iap.{product['id']}.play"
    title = fields.get(f"{key}-name", product["displayName"])
    description = fields.get(f"{key}-description", product["description"])
    if len(title) > TITLE_MAX or len(description) > DESCRIPTION_MAX:
        raise SystemExit(f"{product['id']}: title or description too long for Play")
    regional = [
        {"regionCode": region, "price": entry["price"], "availability": "AVAILABLE"}
        for region, entry in sorted(prices.get("convertedRegionPrices", {}).items())
    ]
    other = prices.get("convertedOtherRegionsPrice", {})
    usd = money("USD", product["priceUsd"])
    return {
        "packageName": package,
        "productId": product["googleProductId"],
        "listings": [{"languageCode": "en-US", "title": title, "description": description}],
        "purchaseOptions": [{
            "purchaseOptionId": purchase_option_id(product["googleProductId"]),
            # legacyCompatible keeps purchases.products.get (used by the server) working.
            "buyOption": {"legacyCompatible": True, "multiQuantityEnabled": False},
            "regionalPricingAndAvailabilityConfigs": regional or [
                {"regionCode": "US", "price": usd, "availability": "AVAILABLE"}],
            "newRegionsConfig": {
                "usdPrice": other.get("usdPrice", usd),
                "eurPrice": other.get("eurPrice", money("EUR", product["priceUsd"])),
                "availability": "AVAILABLE",
            },
        }],
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--key", help="service account JSON key")
    parser.add_argument("--package", default="com.crownroad.game")
    parser.add_argument("--only", help="comma-separated product ids")
    parser.add_argument("--dry-run", action="store_true", help="print the request bodies (US price only) and exit")
    parser.add_argument("--no-activate", action="store_true", help="leave new purchase options as drafts")
    args = parser.parse_args()

    products = json.loads(PRODUCTS.read_text())
    fields = listing_fields()
    missing = [p["id"] for p in products if f"iap.{p['id']}.play-name" not in fields]
    if missing:
        print(f"warning: no Play name in LISTING.md for {', '.join(missing)}; using the catalog's", file=sys.stderr)
    if args.only:
        wanted = set(args.only.split(","))
        unknown = wanted - {p["id"] for p in products}
        if unknown:
            raise SystemExit(f"unknown product ids: {', '.join(sorted(unknown))}")
        products = [p for p in products if p["id"] in wanted]

    if args.dry_run:
        for product in products:
            print(json.dumps(product_body(args.package, product, {}, fields), indent=1))
        print(f"{len(products)} products checked (dry run, nothing sent)", file=sys.stderr)
        return
    if not args.key:
        raise SystemExit("--key is required unless --dry-run")

    token = access_token(args.key)
    base = f"{API}/{args.package}"
    for product in products:
        prices = call(token, "POST", f"{base}/pricing:convertRegionPrices",
                      {"price": money("USD", product["priceUsd"])})
        version = prices.get("regionVersion", {}).get("version")
        if not version:
            raise SystemExit(f"convertRegionPrices returned no regionVersion: {prices}")
        query = urllib.parse.urlencode({
            "allowMissing": "true", "regionsVersion.version": version,
            "updateMask": "listings,purchaseOptions",
        })
        product_id = product["googleProductId"]
        call(token, "PATCH", f"{base}/onetimeproducts/{product_id}?{query}",
             product_body(args.package, product, prices, fields))
        regions = len(prices.get("convertedRegionPrices", {}))
        print(f"  {product_id:<20} US${product['priceUsd']:<6} {regions} regions")

    if not args.no_activate:
        requests = [{"activatePurchaseOptionRequest": {
            "packageName": args.package, "productId": p["googleProductId"],
            "purchaseOptionId": purchase_option_id(p["googleProductId"]),
        }} for p in products]
        call(token, "POST", f"{base}/oneTimeProducts/-/purchaseOptions:batchUpdateStates",
             {"requests": requests})
        print(f"activated {len(requests)} purchase options")


if __name__ == "__main__":
    main()
