import type { CapacitorConfig } from '@capacitor/cli';

const serverUrl = process.env.CAP_SERVER_URL;

const config: CapacitorConfig = {
  appId: 'com.harisherp.salesman',
  appName: 'HarishERP Salesman',
  webDir: 'dist/harisherp-salesman/browser',
  android: { path: 'android-salesman' },
  ios: { path: 'ios-salesman' },
  ...(serverUrl ? { server: { url: serverUrl, cleartext: serverUrl.startsWith('http://') } } : {})
};

export default config;
