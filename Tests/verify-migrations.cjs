const assert = require('node:assert/strict');
const { spawn, spawnSync } = require('node:child_process');
const { pbkdf2Sync, randomBytes, randomUUID } = require('node:crypto');
const { mkdirSync, mkdtempSync, rmSync, writeFileSync } = require('node:fs');
const { createServer } = require('node:net');
const { once } = require('node:events');
const { tmpdir } = require('node:os');
const { join, resolve } = require('node:path');
const { setTimeout: delay } = require('node:timers/promises');

assert.equal(process.env.FILEUPLOADER_TEST_ISOLATED, '1', 'Use a disposable local MariaDB instance');
const client = process.env.FILEUPLOADER_TEST_DB_CLI || 'mariadb';
const dbPort = Number(process.env.FILEUPLOADER_TEST_DB_PORT);
const dbUser = process.env.FILEUPLOADER_TEST_DB_USER || 'root';
const dbPassword = process.env.FILEUPLOADER_TEST_DB_PASSWORD || '';
assert.ok(Number.isInteger(dbPort) && dbPort >= 1 && dbPort <= 65535, 'Set FILEUPLOADER_TEST_DB_PORT');
const suffix = randomBytes(8).toString('hex');
const fresh = 'fileuploader_test_fresh_' + suffix;
const legacy = 'fileuploader_test_legacy_' + suffix;
const project = resolve(__dirname, '../FileUploaderServer');
const configuration = process.env.FILEUPLOADER_TEST_CONFIGURATION || 'Debug';
const dll = join(project, 'bin', configuration, 'net8.0', 'FileUploaderServer.dll');
const adminName = 'integration-admin';
const adminPassword = randomUUID();
const legacyName = 'LegacyUser';
const legacyPassword = randomUUID();
const legacyFileId = '47b6e9d0-23ea-46ae-923a-117ccc31cf8f';
const legacyFileText = 'Content stored by the original version';
const salt = randomBytes(64);
const hash = pbkdf2Sync(legacyPassword, salt, 350000, 64, 'sha512').toString('hex');

function sql(query, database) {
  const args = ['--no-defaults', '--protocol=TCP', '--host=127.0.0.1', '--port=' + dbPort, '--user=' + dbUser,
    '--skip-ssl', '--batch', '--skip-column-names'];
  if (database) args.push('--database=' + database);
  const result = spawnSync(client, args, {
    input: query, encoding: 'utf8', env: { ...process.env, MYSQL_PWD: dbPassword }
  });
  if (result.error) throw result.error;
  assert.equal(result.status, 0, result.stderr);
  return result.stdout.trim();
}

function applicationEnv(database, uploads) {
  const quote = value => '"' + value.replaceAll('"', '""') + '"';
  return {
    ...process.env,
    DOTNET_ENVIRONMENT: 'Development',
    ASPNETCORE_ENVIRONMENT: 'Development',
    ConnectionStrings__DefaultConnection: 'Server=127.0.0.1;Port=' + dbPort + ';Database=' + database
      + ';User ID=' + quote(dbUser) + ';Password=' + quote(dbPassword) + ';SslMode=Disabled;',
    FileStorage__RootPath: uploads,
    Jwt__SigningKey: randomBytes(32).toString('base64'),
    Setup__AdminUserName: adminName,
    Setup__AdminPassword: adminPassword
  };
}

function initialize(env) {
  const result = spawnSync('dotnet', [dll, '--initialize-database'], {
    env, cwd: project, encoding: 'utf8'
  });
  if (result.error) throw result.error;
  assert.equal(result.status, 0, result.stderr + result.stdout);
}

function seedLegacy(uploads) {
  sql(`
    CREATE TABLE Users (
      Id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY, UserName LONGTEXT NOT NULL, Password LONGTEXT NOT NULL,
      RefreshToken LONGTEXT NULL, Roles LONGTEXT NULL, Salt LONGTEXT NOT NULL, RefreshTokenExpiryTime DATETIME(6) NULL
    );
    CREATE TABLE DataFiles (
      id CHAR(36) NOT NULL PRIMARY KEY, name LONGTEXT NOT NULL, description LONGTEXT NOT NULL, filePath LONGTEXT NULL,
      uploader LONGTEXT NULL, creationDate DATETIME(6) NULL, fileType LONGTEXT NULL, isPrivate TINYINT(1) NOT NULL
    );
    INSERT INTO Users (Id, UserName, Password, Salt, Roles)
      VALUES (71, '${legacyName}', '${hash}', '${salt.toString('hex')}', 'User');
    INSERT INTO DataFiles (id,name,description,filePath,uploader,creationDate,fileType,isPrivate)
      VALUES ('${legacyFileId}', 'History', 'Fixture', 'Resources/Files/legacyuser/Private/history.txt',
        'legacyuser', UTC_TIMESTAMP(6), 'text/plain', 1);
  `, legacy);
  const dir = join(uploads, 'legacyuser', 'Private');
  mkdirSync(dir, { recursive: true });
  writeFileSync(join(dir, 'history.txt'), legacyFileText);
}

async function startOnFreePort(env) {
  const reservation = createServer().listen(0, '127.0.0.1');
  await once(reservation, 'listening');
  const url = 'http://127.0.0.1:' + reservation.address().port;
  await new Promise(resolve => reservation.close(resolve));
  const child = spawn('dotnet', [dll, '--urls', url], { env, cwd: project, stdio: ['ignore', 'pipe', 'pipe'] });
  const exited = once(child, 'close');
  let output = '';
  for (const stream of [child.stdout, child.stderr])
    stream.on('data', chunk => output = (output + chunk).slice(-6000));
  try {
    for (let attempt = 0; attempt < 100; attempt++) {
      if (child.exitCode !== null) break;
      try {
        const response = await fetch(url + '/swagger/v1/swagger.json', { signal: AbortSignal.timeout(1000) });
        if (response.ok && child.exitCode === null) return { url, child, exited, getOutput: () => output };
      } catch {
        // The API is still starting.
      }
      await delay(100);
    }
    throw new Error('The isolated API did not start. ' + output);
  } catch (error) {
    child.kill();
    await exited;
    throw error;
  }
}

async function verify() {
  const uploads = mkdtempSync(join(tmpdir(), 'fileuploader-test-'));
  const databases = [];
  let server;
  try {
    for (const database of [fresh, legacy]) {
      sql('CREATE DATABASE ' + database + ' CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;');
      databases.push(database);
    }
    const clean = applicationEnv(fresh, join(uploads, 'fresh'));
    const upgrade = applicationEnv(legacy, join(uploads, 'legacy'));
    initialize(clean);
    const history = sql('SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;', fresh);
    assert.match(history, /AccountProfilesAndSystemSettings/);
    assert.match(history, /RetainDeletedRecords/);
    assert.match(history, /ConfigureUploadSizeLimits/);
    const sizeQuery = 'SELECT MaxFileSizeMiB, MaxBatchSizeMiB FROM SystemSettings WHERE Id = 1;';
    assert.equal(sql(sizeQuery, fresh), '25\t100');
    // Keep an existing settings row while moving it through the latest migration.
    sql("ALTER TABLE SystemSettings DROP COLUMN MaxFileSizeMiB, DROP COLUMN MaxBatchSizeMiB; "
      + "UPDATE SystemSettings SET HourlyUploadLimit=12, BlockedExtensions='exe' WHERE Id=1; "
      + "DELETE FROM __EFMigrationsHistory WHERE MigrationId LIKE '%ConfigureUploadSizeLimits';", fresh);
    initialize(clean);
    assert.equal(sql(sizeQuery, fresh), '25\t100');
    const settingsQuery = 'SELECT Id, Announcement, BlockedExtensions, HourlyUploadLimit, DailyUploadLimit FROM SystemSettings;';
    assert.equal(sql(settingsQuery, fresh), '1\t\texe\t12\t0');
    server = await startOnFreePort(clean);
    const authenticated = await fetch(server.url + '/api/User/login', {
      method: 'POST', headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ userName: adminName, password: adminPassword })
    });
    assert.equal(authenticated.status, 200);
    const administrator = await authenticated.json();
    // Simulate the missing user column from the last migration on the disposable schema.
    sql("ALTER TABLE Users DROP COLUMN DeletedAt; DELETE FROM __EFMigrationsHistory "
      + "WHERE MigrationId LIKE '%RetainDeletedRecords';", fresh);
    const needsUpgrade = await fetch(server.url + '/api/User', {
      headers: { authorization: 'Bearer ' + administrator.token }
    });
    assert.equal(needsUpgrade.status, 503);
    assert.equal((await needsUpgrade.json()).code, 'errorDatabaseUpgrade');
    server.child.kill();
    await server.exited;
    server = undefined;
    console.log('The user directory reports an actionable migration error on an outdated schema.');

    seedLegacy(upgrade.FileStorage__RootPath);
    // The synthetic tables match the first EF migration. Check that the
    // ownership guard refuses them before adding the test history record.
    assert.throws(() => initialize(upgrade), /independently managed schema/);
    sql(`CREATE TABLE __EFMigrationsHistory (
      MigrationId VARCHAR(150) PRIMARY KEY, ProductVersion VARCHAR(32) NOT NULL
    );
    INSERT INTO __EFMigrationsHistory VALUES ('20261130000100_Baseline', '8.0.34');`, legacy);
    initialize(upgrade);
    initialize(upgrade);
    assert.equal(sql(settingsQuery, legacy), '1\t\t\t0\t0');
    assert.equal(sql(sizeQuery, legacy), '25\t100');
    assert.equal(sql('SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;', legacy), history);
    assert.equal(sql('SELECT Id, UserName, Password, IsApproved, Language, Theme, Email FROM Users WHERE Id = 71;', legacy),
      [71, legacyName, hash, 1, 'en', 'light', 'NULL'].join('\t'));
    assert.equal(sql("SELECT OwnerId, isPrivate, UpdatedAt, DeletedAt FROM DataFiles WHERE Id = '" + legacyFileId + "';", legacy),
      '71\t1\tNULL\tNULL');
    assert.equal(sql('SELECT CreatedAt, UpdatedAt, DeletedAt FROM Users WHERE Id = 71;', legacy), 'NULL\tNULL\tNULL');
    assert.equal(sql("SELECT COUNT(*) FROM Users WHERE UserName = '" + adminName + "';", legacy), '1');
    console.log('Fresh schema, legacy upgrade and repeated initialization passed.');

    server = await startOnFreePort(upgrade);
    const response = await fetch(server.url + '/api/User/login', {
      method: 'POST', headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ userName: legacyName, password: legacyPassword })
    });
    assert.equal(response.status, 200);
    const session = await response.json();
    assert.equal(session.id, 71);
    const file = await fetch(server.url + '/api/File/' + legacyFileId + '/content', {
      headers: { authorization: 'Bearer ' + session.token }
    });
    assert.equal(file.status, 200);
    assert.equal(await file.text(), legacyFileText);
    console.log('Legacy password login and private file download passed.');

    const suite = spawn(process.execPath, ['--test', join(__dirname, 'v2-api.test.cjs')], {
      env: { ...process.env, FILEUPLOADER_TEST_URL: server.url,
        FILEUPLOADER_TEST_ADMIN: adminName, FILEUPLOADER_TEST_PASSWORD: adminPassword },
      stdio: 'inherit'
    });
    const [exitCode] = await once(suite, 'close');
    assert.equal(exitCode, 0, 'API integration tests failed');
  } catch (error) {
    if (server) console.error(server.getOutput());
    throw error;
  } finally {
    if (server) {
      server.child.kill();
      await server.exited;
    }
    try {
      for (const database of databases) sql('DROP DATABASE ' + database + ';');
    } finally {
      rmSync(uploads, { recursive: true, force: true });
    }
  }
}

verify().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
