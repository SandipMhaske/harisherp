// Dev-server proxy targets come from harisherp/.env (see .env.example); no secrets belong here.
const fs = require('node:fs');
const path = require('node:path');
const envFile = path.join(__dirname, '.env');
if (fs.existsSync(envFile) && typeof process.loadEnvFile === 'function') process.loadEnvFile(envFile);

function required(name) {
  const value = process.env[name];
  if (!value) throw new Error(`${name} must be set (see src/frontend/harisherp/.env.example).`);
  return value.replace(/\/+$/, '');
}

const apiTarget = required('API_PROXY_TARGET');
const authTarget = required('AUTH_PROXY_TARGET');

module.exports = {
  '/auth-api': {
    target: authTarget,
    secure: false,
    changeOrigin: true,
    pathRewrite: { '^/auth-api': '' }
  },
  '/api': {
    target: apiTarget,
    secure: false,
    changeOrigin: true
  },
  '/hubs': {
    target: apiTarget,
    secure: false,
    changeOrigin: true,
    ws: true
  },
  '/connect': {
    target: authTarget,
    secure: false,
    changeOrigin: true
  },
  '/.well-known': {
    target: authTarget,
    secure: false,
    changeOrigin: true
  },
  '/Admin': {
    target: authTarget,
    secure: false,
    changeOrigin: true
  }
};