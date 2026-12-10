"""Run against a fresh local Development instance with the test admin credentials."""
import argparse
import http.cookiejar
import io
import os
import json
import re
import urllib.error
import urllib.parse
import urllib.request
import zipfile


parser = argparse.ArgumentParser()
parser.add_argument("--url", default="http://127.0.0.1:5185")
parser.add_argument("--admin", required=True)
parser.add_argument("--pdf", action="store_true")
args = parser.parse_args()
import getpass
admin_password = os.environ.get("AREX_TEST_ADMIN_PASSWORD") or getpass.getpass("Test admin password: ")


def browser():
    return urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))


def request(client, path, status=200, data=None, headers=None):
    if data is not None and not isinstance(data, bytes):
        data = urllib.parse.urlencode(data).encode()
    message = urllib.request.Request(args.url + path, data=data, headers=headers or {})
    try:
        response = client.open(message, timeout=30)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        body = response.read()
        assert response.code == status, (path.split("?")[0], response.code, status)
        return body, urllib.parse.urlsplit(response.url).path


def fields(html, action):
    pattern = rb"<form method='post' action='" + re.escape(action.encode()) + rb"'>(.*?)</form>"
    form = re.search(pattern, html, re.S)[1]
    return {key.decode(): value.decode() for key, value in re.findall(rb"type='hidden' name='([^']+)' value='([^']*)'", form)}


def submit(client, action, values=None, page=None, status=200):
    html = request(client, page or action)[0]
    return request(client, action, status, dict(fields(html, action), **(values or {})))


def sign_in(username, password):
    client = browser()
    _, path = submit(client, "/login", {"username": username, "password": password})
    return client, path


def enroll(client, name, phone):
    html, _ = submit(client, "/participants", {"firstName": name, "lastName": "Synthetic", "phone": phone}, "/participants/new")
    return re.search(rb"href='(/survey/[A-F0-9]+)'", html)[1].decode()


from concurrent.futures import ThreadPoolExecutor

devices = [sign_in(args.admin, admin_password) for _ in range(3)]
assert all(path == "/participants/new" for _, path in devices)
admin = devices[0][0]
submit(browser(), "/login", {"username": "0000000001", "password": "0000000001"}, status=401)
for path in ("/dashboard", "/employees", "/questions", "/report"):
    request(admin, path, 404)
with ThreadPoolExecutor(max_workers=3) as pool:
    invitations = list(pool.map(
        lambda item: enroll(item[1][0], f"StudentTest{item[0]}", f"0900000100{item[0]}"),
        enumerate(devices, 1),
    ))
submit(devices[1][0], "/participants",
       {"firstName": "Duplicate", "lastName": "Synthetic", "phone": "09000001001"},
       "/participants/new", status=409)
guest = browser()
for path in invitations:
    page = request(guest, path)[0]
    options = dict(re.findall(rb"name='(q\d+)' value='([^']+)'", page))
    assert len(options) == 6
    answers = {key.decode(): value.decode() for key, value in options.items()}
    markup, _ = submit(guest, path, dict(year="1380", major="Math", degree="BS", job="Student", **answers))
    assert b"t.me/dollarclub_arex" in markup

xlsx = request(admin, "/report?format=xlsx")[0]
with zipfile.ZipFile(io.BytesIO(xlsx)) as archive:
    strings = archive.read("xl/sharedStrings.xml")
    assert all(f"StudentTest{i}".encode() in strings for i in range(1, 4))
    assert all(value.encode() in strings for value in ("1380", "Math", "BS", "Student"))
    assert b'r="R2"' in archive.read("xl/worksheets/sheet1.xml")
if args.pdf:
    assert request(admin, "/report?format=pdf")[0].startswith(b"%PDF-")
submit(devices[1][0], "/logout", page="/participants")
assert request(devices[1][0], "/participants")[1] == "/login"
assert request(admin, "/participants")[1] == "/participants"
print("PASS: three sessions, concurrent registration, duplicate rejection, fixed survey, report and independent logout")
