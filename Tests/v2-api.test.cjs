const assert = require('node:assert/strict');
const { randomUUID } = require('node:crypto');
const { test } = require('node:test');

const url = new URL(process.env.FILEUPLOADER_TEST_URL ?? 'http://127.0.0.1:15105');
const adminName = process.env.FILEUPLOADER_TEST_ADMIN;
const adminPassword = process.env.FILEUPLOADER_TEST_PASSWORD;
assert.equal(url.hostname, '127.0.0.1', 'Run against a loopback test server');
assert.equal(process.env.FILEUPLOADER_TEST_ISOLATED, '1', 'Use a disposable test database and upload directory');
assert.ok(adminName && adminPassword, 'Set test administrator credentials');

async function request(path, { method = 'GET', token, cookie, json, body } = {}) {
  const headers = {};
  if (cookie) headers.cookie = cookie;
  if (token) headers.authorization = 'Bearer ' + token;
  if (json !== undefined) {
    headers['content-type'] = 'application/json';
    body = JSON.stringify(json);
  }
  return fetch(new URL('/api/' + path, url), { method, headers, body });
}

async function expectStatus(response, expected) {
  assert.equal(response.status, expected, response.url + ' ' + (response.status === expected ? '' : await response.text()));
  return response;
}

test('approval, role visibility, profile, settings, audit and concurrent upload quota', async () => {
  const unique = randomUUID().slice(0, 8);
  const credentials = { userName: 'v2-' + unique, password: randomUUID() };
  const profile = { displayName: 'Visible ' + unique, birthName: 'Private ' + unique, language: 'hu', theme: 'dark' };
  const admin = (await (await expectStatus(await request('User/login', {
    method: 'POST', json: { userName: adminName, password: adminPassword }
  }), 200)).json()).token;
  const settings = await (await expectStatus(await request('System/settings', { token: admin }), 200)).json();
  const created = await (await expectStatus(await request('User/registration', {
    method: 'POST', json: { ...credentials, email: unique + '@example.test' }
  }), 201)).json();
  assert.equal(created.isApproved, false);

  let uploadedId;
  let member;
  let otherAccount;
  try {
    const pendingLogin = await expectStatus(await request('User/login', { method: 'POST', json: credentials }), 403);
    assert.equal((await pendingLogin.json()).code, 'errorApprovalRequired');

    const pending = await (await expectStatus(await request(
      'User?selectedType=Pending&filterNameSearch=' + credentials.userName, { token: admin }), 200)).json();
    assert.equal(pending.listOfData[0].id, created.id);
    await expectStatus(await request('User/' + created.id + '/approve', { method: 'POST', token: admin }), 204);
    await expectStatus(await request('User/' + created.id, { method: 'PUT', token: admin, json: { role: 'User' } }), 204);
    member = (await (await expectStatus(await request('User/login', {
      method: 'POST', json: credentials
    }), 200)).json()).token;

    await expectStatus(await request('User/me', { method: 'PUT', token: member, json: profile }), 204);
    const own = await (await expectStatus(await request('User/me', { token: member }), 200)).json();
    assert.equal(own.role, 'User');
    for (const [field, value] of Object.entries(profile)) assert.equal(own[field], value);

    const peerCredentials = { userName: 'peer-' + unique, password: randomUUID() };
    otherAccount = await (await expectStatus(await request('User/registration', {
      method: 'POST', token: admin,
      json: { ...peerCredentials, email: 'peer-' + unique + '@example.test', role: 'User' }
    }), 201)).json();
    assert.equal(otherAccount.isApproved, true);

    const sortedUpdated = await (await expectStatus(await request('User?filterNameSearch=' + unique
      + '&sortBy=updated&isDescendingOrder=true&pageSize=1', { token: admin }), 200)).json();
    assert.equal(sortedUpdated.summary.totalCount, 2);
    assert.equal(sortedUpdated.listOfData[0].id, created.id);
    const sortedRole = await (await expectStatus(await request('User?sortBy=role&pageSize=1',
      { token: admin }), 200)).json();
    assert.equal(sortedRole.listOfData[0].roles, 'Administrator');

    const directory = await (await expectStatus(await request(
      'User?page=0&pageSize=10&selectedType=all&isDescendingOrder=false&filterNameSearch=&deletedOnly=false',
      { token: admin }), 200)).json();
    assert.ok(directory.listOfData.some(account => account.id === created.id));
    const nextPage = await (await expectStatus(await request(
      'User?page=1&pageSize=1&filterNameSearch=' + credentials.userName, { token: admin }), 200)).json();
    assert.equal(nextPage.summary.totalCount, 1);
    assert.deepEqual(nextPage.listOfData, []);

    const list = await (await expectStatus(await request('User?filterNameSearch=' + unique, { token: member }), 200)).json();
    const ownRow = list.listOfData.find(account => account.id === created.id);
    const peerRow = list.listOfData.find(account => account.id === otherAccount.id);
    assert.equal(ownRow.roles, 'User');
    assert.equal(ownRow.birthName, undefined);
    assert.equal(peerRow.roles, null);
    assert.equal(peerRow.isApproved, null);
    const privateSort = await (await expectStatus(await request('User?sortBy=role&filterNameSearch=' + unique,
      { token: member }), 200)).json();
    assert.deepEqual(privateSort.listOfData, list.listOfData);
    const uncontrolled = await (await expectStatus(await request('User?selectedType=Administrator', {
      token: member
    }), 200)).json();
    assert.ok(uncontrolled.listOfData.every(account => account.id === created.id || account.roles === null));
    await expectStatus(await request('System/settings', { token: member }), 403);
    await expectStatus(await request('System/audit', { token: member }), 403);

    const announcement = 'Integration test ' + unique;
    await expectStatus(await request('System/settings', { method: 'PUT', token: admin, json: {
      announcement, blockedExtensions: '.exe', hourlyUploadLimit: 1, dailyUploadLimit: 0
    } }), 204);
    const publicSettings = await (await expectStatus(await request('System/announcement', { token: member }), 200)).json();
    assert.deepEqual(publicSettings, { message: announcement });

    function upload(name) {
      const body = new FormData();
      body.append('files', new Blob(['test']), name);
      body.append('isPrivate', 'true');
      return request('File', { method: 'POST', token: member, body });
    }
    const blocked = await expectStatus(await upload('fixture.EXE'), 415);
    assert.equal((await blocked.json()).code, 'errorBlockedExtension');
    const attempts = await Promise.all([upload('first.txt'), upload('second.txt')]);
    assert.deepEqual(attempts.map(result => result.status).sort(), [201, 429],
      await Promise.all(attempts.map(result => result.clone().text())).then(lines => lines.join('\n')));
    uploadedId = (await attempts.find(result => result.status === 201).json())[0].id;
    const file = await expectStatus(await request('File/' + uploadedId + '/content', { token: member }), 200);
    assert.equal(await file.text(), 'test');
    assert.match(file.headers.get('content-disposition'), /^attachment/);
    const peer = (await (await expectStatus(await request('User/login', {
      method: 'POST', json: peerCredentials
    }), 200)).json()).token;
    await expectStatus(await request('File/' + uploadedId + '/content'), 401);
    await expectStatus(await request('File/' + uploadedId + '/content', { token: peer }), 404);
    await expectStatus(await request('File/' + uploadedId + '/content?preview=true', { token: peer }), 404);
    await expectStatus(await request('File/' + uploadedId, { method: 'PUT', token: peer,
      json: { name: 'Updated file', description: 'Fixture', isPrivate: false } }), 404);
    await expectStatus(await request('File/' + uploadedId, { method: 'DELETE', token: peer }), 404);
    await expectStatus(await request('File/' + uploadedId + '/content', { token: admin }), 200);
    await expectStatus(await request('File/' + uploadedId, { method: 'PUT', token: member,
      json: { name: 'Updated file', description: 'Fixture', isPrivate: false } }), 204);
    await expectStatus(await request('File/' + uploadedId + '/content?preview=true', { token: peer }), 415);
    const shared = await expectStatus(await request('File/' + uploadedId + '/content', { token: peer }), 200);
    assert.equal(await shared.text(), 'test');
    await expectStatus(await request('File/' + uploadedId, { method: 'DELETE', token: member }), 204);
    await expectStatus(await request('File/' + uploadedId + '/content', { token: admin }), 404);
    await expectStatus(await request('File?deletedOnly=true', { token: peer }), 403);
    await expectStatus(await request('File/' + uploadedId + '/restore', { method: 'POST', token: member }), 403);
    const deletedFiles = await (await expectStatus(await request('File?deletedOnly=true&filterNameSearch=Updated%20file',
      { token: admin }), 200)).json();
    const deleted = deletedFiles.listOfData.find(item => item.id === uploadedId);
    assert.ok(deleted.creationDate && deleted.updatedAt && deleted.deletedAt);
    assert.equal(deleted.canManage, false);

    await expectStatus(await request('File/' + uploadedId + '/restore', { method: 'POST', token: admin }), 204);
    const restored = await expectStatus(await request('File/' + uploadedId + '/content', { token: peer }), 200);
    assert.equal(await restored.text(), 'test');
    const activeFiles = await (await expectStatus(await request('File?filterNameSearch=Updated%20file', { token: member }), 200)).json();
    assert.equal(activeFiles.listOfData.find(item => item.id === uploadedId).deletedAt, null);
    await expectStatus(await request('File/' + uploadedId, { method: 'DELETE', token: member }), 204);

    const hourly = await expectStatus(await upload('third.txt'), 429);
    assert.equal((await hourly.json()).code, 'errorHourlyQuota');
    await expectStatus(await request('System/settings', { method: 'PUT', token: admin, json: {
      announcement, blockedExtensions: '.exe', hourlyUploadLimit: 0, dailyUploadLimit: 1
    } }), 204);
    const daily = await expectStatus(await upload('daily.txt'), 429);
    assert.equal((await daily.json()).code, 'errorDailyQuota');

    await expectStatus(await request('User/' + otherAccount.id, { method: 'DELETE', token: admin }), 204);
    await expectStatus(await request('User/me', { token: peer }), 401);
    const disabledLogin = await expectStatus(await request('User/login', { method: 'POST', json: peerCredentials }), 401);
    assert.equal((await disabledLogin.json()).code, 'errorInvalidCredentials');
    await expectStatus(await request('User?deletedOnly=true', { token: member }), 403);
    await expectStatus(await request('User/' + otherAccount.id + '/restore', { method: 'POST', token: member }), 403);
    const deletedUsers = await (await expectStatus(await request(
      'User?deletedOnly=true&filterNameSearch=' + peerCredentials.userName, { token: admin }), 200)).json();
    const deletedAccount = deletedUsers.listOfData.find(item => item.id === otherAccount.id);
    assert.ok(deletedAccount.createdAt && deletedAccount.updatedAt && deletedAccount.deletedAt);
    await expectStatus(await request('User/' + otherAccount.id + '/restore', { method: 'POST', token: admin }), 204);
    await expectStatus(await request('User/me', { token: peer }), 401);
    await expectStatus(await request('User/login', { method: 'POST', json: peerCredentials }), 200);

    const audit = await (await expectStatus(await request('System/audit?pageSize=100', { token: admin }), 200)).json();
    assert.ok(audit.listOfData.some(entry => entry.actorId === created.id && entry.action === 'file.upload' && entry.fileCount === 1));
    assert.ok(audit.listOfData.some(entry => entry.action === 'account.approved' && entry.target === String(created.id)));
    assert.ok(audit.listOfData.some(entry => entry.action === 'session.login' && entry.actorId === created.id));
    assert.ok(audit.listOfData.some(entry => entry.action === 'account.profile.updated' && entry.actorId === created.id));
    assert.ok(audit.listOfData.some(entry => entry.action === 'system.settings.updated'));
    for (const action of ['file.updated', 'file.deleted', 'file.restored'])
      assert.ok(audit.listOfData.some(entry => entry.action === action && entry.target === uploadedId));
    for (const action of ['account.deleted', 'account.restored'])
      assert.ok(audit.listOfData.some(entry => entry.action === action && entry.target === String(otherAccount.id)));
    uploadedId = undefined;
  } finally {
    if (uploadedId && member) await request('File/' + uploadedId, { method: 'DELETE', token: member });
    await expectStatus(await request('System/settings', { method: 'PUT', token: admin, json: settings }), 204);
    if (otherAccount) await expectStatus(await request('User/' + otherAccount.id, { method: 'DELETE', token: admin }), 204);
    await expectStatus(await request('User/' + created.id, { method: 'DELETE', token: admin }), 204);
  }
});

test('filters and sorts files and audit entries before paging', async () => {
  const login = await expectStatus(await request('User/login', {
    method: 'POST', json: { userName: adminName, password: adminPassword }
  }), 200);
  const token = (await login.json()).token;
  const marker = randomUUID().slice(0, 8);
  const ids = [];

  async function upload(name) {
    const body = new FormData();
    body.append('files', new Blob(['fixture']), name);
    body.append('isPrivate', 'true');
    const saved = await expectStatus(await request('File', { method: 'POST', token, body }), 201);
    ids.push((await saved.json())[0].id);
  }

  async function list(path) {
    return (await expectStatus(await request(path, { token }), 200)).json();
  }

  try {
    await upload('z-' + marker + '.txt');
    await upload('a-' + marker + '.txt');
    const query = 'File?filterNameSearch=' + marker + '&pageSize=1';
    const first = await list(query + '&sortBy=created&isDescendingOrder=false&page=0');
    const second = await list(query + '&sortBy=created&isDescendingOrder=false&page=1');
    assert.equal(first.summary.totalCount, 2);
    assert.equal(first.listOfData[0].id, ids[0]);
    assert.equal(second.listOfData[0].id, ids[1]);
    const reversed = await list(query + '&sortBy=created&isDescendingOrder=true');
    assert.equal(reversed.listOfData[0].id, ids[1]);

    await expectStatus(await request('File/' + ids[0] + '/content', { token }), 200);
    const audit = 'System/audit?filterNameSearch=' + ids[0] + '&sortBy=action&pageSize=1';
    const alphabetical = await list(audit + '&isDescendingOrder=false');
    const last = await list(audit + '&isDescendingOrder=true');
    assert.equal(alphabetical.summary.totalCount, 2);
    assert.equal(alphabetical.listOfData[0].action, 'file.download');
    assert.equal(last.listOfData[0].action, 'file.upload');

    const localized = await list('System/audit?filterNameSearch=F%C3%A1jllet%C3%B6lt%C3%A9s&actionMatches=file.download');
    assert.ok(localized.summary.totalCount > 0);
    assert.ok(localized.listOfData.every(entry => entry.action === 'file.download'));
  } finally {
    for (const id of ids)
      await expectStatus(await request('File/' + id, { method: 'DELETE', token }), 204);
  }
});

test('administrator settings enforce separate file and batch size limits', async () => {
  const loggedIn = await expectStatus(await request('User/login', {
    method: 'POST', json: { userName: adminName, password: adminPassword }
  }), 200);
  const token = (await loggedIn.json()).token;
  const settings = await (await expectStatus(await request('System/settings', { token }), 200)).json();
  const configure = json => request('System/settings', { method: 'PUT', token, json });
  const ids = [];
  const mib = 1024 * 1024;

  function upload(sizes) {
    const body = new FormData();
    for (const [index, size] of sizes.entries())
      body.append('files', new Blob([new Uint8Array(size)]), 'size-fixture-' + index + '.txt');

    return request('File', { method: 'POST', token, body });
  }

  try {
    await expectStatus(await configure({ ...settings, maxFileSizeMiB: 26 }), 400);
    const invalid = await expectStatus(await configure({ ...settings, maxFileSizeMiB: 2, maxBatchSizeMiB: 1 }), 400);
    assert.equal((await invalid.json()).code, 'errorUploadLimitOrder');
    await expectStatus(await configure({ ...settings, maxFileSizeMiB: 1, maxBatchSizeMiB: 2 }), 204);

    const limits = await (await expectStatus(await request('System/upload-limits', { token }), 200)).json();
    assert.deepEqual(limits, { maxFileSizeMiB: 1, maxBatchSizeMiB: 2 });

    const oversizedFile = await expectStatus(await upload([mib + 1]), 413);
    assert.equal((await oversizedFile.json()).code, 'errorConfiguredFileSize');
    const oversizedBatch = await expectStatus(await upload([mib, mib, 1]), 413);
    assert.equal((await oversizedBatch.json()).code, 'errorConfiguredBatchSize');

    const atLimits = await expectStatus(await upload([mib, mib]), 201);
    ids.push(...(await atLimits.json()).map(file => file.id));
    assert.equal(ids.length, 2);
  } finally {
    await expectStatus(await configure(settings), 204);
    for (const id of ids)
      await expectStatus(await request('File/' + id, { method: 'DELETE', token }), 204);
  }
});

test('session cookie rotates on refresh and signing out revokes the active session', async () => {
  const login = await expectStatus(await request('User/login', {
    method: 'POST', json: { userName: adminName, password: adminPassword }
  }), 200);
  const original = await login.json();
  const header = login.headers.get('set-cookie');
  assert.match(header, /httponly/i);
  assert.match(header, /samesite=strict/i);
  assert.match(header, /path=\/api\/Token/i);
  assert.equal(login.headers.get('cache-control'), 'no-store');
  const cookie = header.split(';')[0];
  const refresh = cookie => request('Token/refresh', { method: 'POST', cookie, json: {} });

  await expectStatus(await refresh(), 401);
  const renewed = await expectStatus(await refresh(cookie), 200);
  const rotatedCookie = renewed.headers.get('set-cookie').split(';')[0];
  const renewedSession = await renewed.json();
  assert.notEqual(rotatedCookie, cookie);
  assert.equal(renewedSession.id, original.id);
  await expectStatus(await refresh(cookie), 401);
  await expectStatus(await request('User/me', { token: renewedSession.token }), 200);

  const logout = await expectStatus(await request('Token/revoke', {
    method: 'POST', cookie: rotatedCookie, json: {}
  }), 204);
  assert.match(logout.headers.get('set-cookie'), /fileuploader_session=;/);
  await expectStatus(await refresh(rotatedCookie), 401);
  await expectStatus(await request('User/me', { token: renewedSession.token }), 401);
});
