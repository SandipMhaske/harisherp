import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const envFile = path.join(here, '..', '.env');
if (fs.existsSync(envFile) && typeof process.loadEnvFile === 'function') process.loadEnvFile(envFile);

function required(name) {
  const value = process.env[name];
  if (!value) throw new Error(`${name} must be set (see src/frontend/harisherp/.env.example).`);
  return value;
}

const src = path.resolve(here, '../../..');
const api = path.join(src, 'backend/HarishERP.Api/HarishERP.Api.csproj');
const infra = path.join(src, 'backend/HarishERP.Infrastructure/HarishERP.Infrastructure.csproj');
const authServer = path.join(src, 'authserver/HarishERP.AuthServer.Api/HarishERP.AuthServer.Api.csproj');
const sqlServer = required('E2E_SQL_SERVER');
const database = required('E2E_API_DATABASE');
const authDatabase = required('E2E_AUTH_DATABASE');
const connection = required('E2E_API_CONNECTION');

function run(command, args, env = process.env) {
  console.log(`> ${command} ${args.join(' ')}`);
  execFileSync(command, args, { stdio: 'inherit', env });
}

function resetDatabase(name) {
  run('sqlcmd', ['-S', sqlServer, '-E', '-Q',
    `IF DB_ID('${name}') IS NOT NULL DROP DATABASE [${name}]; CREATE DATABASE [${name}];`]);
}

console.log('Preparing isolated E2E databases (never touches the configured app databases).');
resetDatabase(database);
run('dotnet', ['build', api, '-v', 'q']);
run('dotnet', ['ef', 'database', 'update', '--project', infra, '--startup-project', api, '--no-build'],
  { ...process.env, ConnectionStrings__Default: connection });

// Separate AuthServer DB; its schema is created by the app on startup.
resetDatabase(authDatabase);
run('dotnet', ['build', authServer, '-v', 'q']);
console.log('E2E databases ready.');