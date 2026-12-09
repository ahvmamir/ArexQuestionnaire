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


admin, path = sign_in(args.admin, admin_password)
assert path == "/dashboard"
for national_id, phone, name in [("0000000001", "09000000001", "FirstTest"), ("0000000002", "09000000002", "SecondTest")]:
    submit(admin, "/employees", {"first": name, "last": "Synthetic", "nationalId": national_id, "phone": phone})

employee, path = sign_in("0000000001", "0000000001")
assert path == "/password"
assert request(employee, "/participants")[1] == "/password"
submit(employee, "/password", {"password": "1234567", "confirm": "1234567"}, status=400)
submit(employee, "/password", {"password": "001234567", "confirm": "001234567"})
old = enroll(employee, "OldInvite", "09000001001")
other, path = sign_in("0000000002", "0000000002")
assert path == "/password"
submit(other, "/password", {"password": "00987654", "confirm": "00987654"})
assert b"OldInvite" not in request(other, "/participants")[0]
assert b"OldInvite" in request(employee, "/participants")[0]
assert b"OldInvite" in request(admin, "/participants")[0]
request(employee, "/employees", 403)
request(employee, "/report/students?format=xlsx", 403)

questions = request(admin, "/questions")[0]
question = fields(questions, "/questions/save")
submit(admin, "/questions/save", {"title": "Synthetic versioned question", "options": "First\nSecond"}, "/questions")
submit(admin, "/questions/publish", page="/questions")
new = enroll(admin, "NewInvite", "09000001002")
guest = browser()
for path, count in [(old, 6), (new, 7)]:
    page = request(guest, path)[0]
    options = dict(re.findall(rb"name='(q\d+)' value='([^']+)'", page))
    assert len(options) == count
    answers = {key.decode(): value.decode() for key, value in options.items()}
    markup, _ = submit(guest, path, dict(year="1380", major="Math", degree="BS", job="Student", **answers))
    assert b"t.me/dollarclub_arex" in markup

dashboard = request(admin, "/dashboard")[0]
assert b"status=completed" in dashboard and b"report/answers?version=1" in dashboard
assert b"OldInvite" in request(admin, "/participants?status=completed")[0]
xlsx = request(admin, "/report/students?status=completed&format=xlsx")[0]
with zipfile.ZipFile(io.BytesIO(xlsx)) as archive:
    assert b"OldInvite" in archive.read("xl/sharedStrings.xml")
    assert b"NewInvite" in archive.read("xl/sharedStrings.xml")
if args.pdf:
    assert request(admin, "/report/answers?version=1&format=pdf")[0].startswith(b"%PDF-")
submit(admin, "/employees/1/reset", page="/employees")
assert request(employee, "/participants")[1] == "/login"
employee, path = sign_in("0000000001", "0000000001")
assert path == "/password"
submit(admin, "/employees/1/toggle", page="/employees")
assert request(employee, "/password")[1] == "/login"
print("PASS: role boundaries, password reset and revocation, invitations, versioned answers and reports")

