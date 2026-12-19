// Google Drive upload helper for invoice and expense attachments.
//
// Google Drive integration via Google Identity Services + REST API v3.
// No backend needed - runs entirely in the browser.
//
// REQUIRES a Google Cloud OAuth 2.0 Client ID (Web), `googleClientId`, authorized origin,
// scope `https://www.googleapis.com/auth/drive.file`. NOT no-API. NOT verified at runtime here
// (no Google credentials / network in this environment). HarishERP's verified no-API Google
// Drive backup is `deployment\scripts\Backup-HarishERP.ps1` (Google Drive for Desktop sync).
// NOTE: reference uploads JSON (`uploadJSON`, for app backup) + PDF (`uploadPDF`); it has NO
// generic binary upload, so SQL `.bak` needs Drive-for-Desktop or an added `uploadFile`.
// v1.10.6 (reference): `listBackupsInFolder`/`downloadFileText` removed; upload-only; no restore-from-Drive.

const SCOPES = 'https://www.googleapis.com/auth/drive.file';
const DISCOVERY_DOC = 'https://www.googleapis.com/discovery/v1/apis/drive/v3/rest';

// Reference exports DISCOVERY_DOC; it is unused internally. Kept for parity.
void DISCOVERY_DOC;

interface GoogleTokenResponse {
  error?: string;
  access_token?: string;
  expires_in?: number;
}

interface GoogleTokenClient {
  requestAccessToken(opts?: { prompt?: string }): void;
}

declare global {
  interface Window {
    google?: {
      accounts?: {
        oauth2?: {
          initTokenClient(cfg: {
            client_id: string;
            scope: string;
            callback: (response: GoogleTokenResponse) => void;
          }): GoogleTokenClient;
          revoke?(token: string): void;
        };
      };
    };
  }
}

let tokenClient: GoogleTokenClient | null = null;
let accessToken: string | null = null;
let tokenExpiry = 0;

// Dynamically load Google Identity Services script
function loadGIS(): Promise<void> {
  return new Promise((resolve, reject) => {
    if (window.google?.accounts?.oauth2) {
      resolve();
      return;
    }
    const script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.onload = () => resolve();
    script.onerror = () => reject(new Error('Failed to load Google Identity Services'));
    document.head.appendChild(script);
  });
}

// Initialize the token client with user's Client ID
export async function initGoogleDrive(clientId: string): Promise<{ success: boolean; error?: string }> {
  await loadGIS();
  return new Promise((resolve) => {
    tokenClient = window.google!.accounts!.oauth2!.initTokenClient({
      client_id: clientId,
      scope: SCOPES,
      callback: (response: GoogleTokenResponse) => {
        if (response.error) {
          resolve({ success: false, error: response.error });
          return;
        }
        accessToken = response.access_token ?? null;
        tokenExpiry = Date.now() + ((response.expires_in ?? 0) * 1000);
        resolve({ success: true });
      },
    });
    // Request token immediately
    tokenClient.requestAccessToken({ prompt: 'consent' });
  });
}

// Check if connected and token is valid
export function isConnected(): boolean {
  return !!accessToken && Date.now() < tokenExpiry;
}

// Silently refresh token (or prompt if needed)
export async function ensureToken(clientId: string): Promise<boolean> {
  if (isConnected()) return true;
  if (!clientId) return false;
  await loadGIS();
  return new Promise((resolve) => {
    tokenClient = window.google!.accounts!.oauth2!.initTokenClient({
      client_id: clientId,
      scope: SCOPES,
      callback: (response: GoogleTokenResponse) => {
        if (response.error) {
          resolve(false);
          return;
        }
        accessToken = response.access_token ?? null;
        tokenExpiry = Date.now() + ((response.expires_in ?? 0) * 1000);
        resolve(true);
      },
    });
    // Try silent, fallback to prompt
    tokenClient.requestAccessToken({ prompt: '' });
  });
}

// Disconnect
export function disconnect(): void {
  if (accessToken) {
    window.google?.accounts?.oauth2?.revoke?.(accessToken);
  }
  accessToken = null;
  tokenExpiry = 0;
  tokenClient = null;
}

// Find or create a folder in Google Drive
export async function findOrCreateFolder(folderName: string): Promise<string> {
  if (!accessToken) throw new Error('Not connected to Google Drive');

  // Search for existing folder
  const searchRes = await fetch(
    `https://www.googleapis.com/drive/v3/files?q=${encodeURIComponent(
      `name='${folderName}' and mimeType='application/vnd.google-apps.folder' and trashed=false`
    )}&fields=files(id,name)`,
    { headers: { Authorization: `Bearer ${accessToken}` } }
  );

  const searchData = await searchRes.json();
  if (searchData.files?.length > 0) {
    return searchData.files[0].id;
  }

  // Create folder
  const createRes = await fetch('https://www.googleapis.com/drive/v3/files', {
    method: 'POST',
    headers: {
      Authorization: `Bearer ${accessToken}`,
      'Content-Type': 'application/json',
    },
    body: JSON.stringify({
      name: folderName,
      mimeType: 'application/vnd.google-apps.folder',
    }),
  });

  const folder = await createRes.json();
  return folder.id;
}

// Upload a PDF file to a specific folder
export async function uploadPDF(
  fileName: string,
  pdfBlob: Blob,
  folderId: string | null
): Promise<{ id?: string; name?: string; webViewLink?: string }> {
  if (!accessToken) throw new Error('Not connected to Google Drive');

  const metadata = {
    name: fileName,
    mimeType: 'application/pdf',
    parents: folderId ? [folderId] : [],
  };

  // Use multipart upload
  const boundary = '---gstbiller' + Date.now();
  const body =
    `--${boundary}\r\n` +
    'Content-Type: application/json; charset=UTF-8\r\n\r\n' +
    JSON.stringify(metadata) + '\r\n' +
    `--${boundary}\r\n` +
    'Content-Type: application/pdf\r\n' +
    'Content-Transfer-Encoding: base64\r\n\r\n' +
    (await blobToBase64(pdfBlob)) + '\r\n' +
    `--${boundary}--`;

  const res = await fetch(
    'https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id,name,webViewLink',
    {
      method: 'POST',
      headers: {
        Authorization: `Bearer ${accessToken}`,
        'Content-Type': `multipart/related; boundary=${boundary}`,
      },
      body,
    }
  );

  if (!res.ok) {
    const err = await res.json();
    throw new Error(err.error?.message || 'Upload failed');
  }

  return await res.json();
}

function blobToBase64(blob: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      const base64 = (reader.result as string).split(',')[1];
      resolve(base64);
    };
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(blob);
  });
}

// List JSON backups in a folder (app-created files only under `drive.file`).
export async function listJSONBackups(folderName: string): Promise<
  Array<{ id: string; name: string; modifiedTime?: string; size?: string }>
> {
  if (!accessToken) throw new Error('Not connected to Google Drive');
  const folderId = await findOrCreateFolder(folderName);
  const q = `'${folderId}' in parents and mimeType='application/json' and trashed=false`;
  const res = await fetch(
    `https://www.googleapis.com/drive/v3/files?q=${encodeURIComponent(q)}` +
      '&orderBy=modifiedTime%20desc&fields=files(id,name,modifiedTime,size)&pageSize=50',
    { headers: { Authorization: `Bearer ${accessToken}` } }
  );
  if (!res.ok) {
    const err = await res.json().catch(() => ({}));
    throw new Error(err.error?.message || 'Could not list Drive backups');
  }
  const data = await res.json();
  return data.files ?? [];
}

// Download one Drive file as text (JSON backup / saved invoice data).
export async function downloadFileText(fileId: string): Promise<string> {
  if (!accessToken) throw new Error('Not connected to Google Drive');
  const res = await fetch(
    `https://www.googleapis.com/drive/v3/files/${encodeURIComponent(fileId)}?alt=media`,
    { headers: { Authorization: `Bearer ${accessToken}` } }
  );
  if (!res.ok) {
    const err = await res.json().catch(() => ({}));
    throw new Error(err.error?.message || 'Could not download the Drive file');
  }
  return await res.text();
}

// Upload a JSON file (e.g. an app backup) to a folder. Same multipart pattern as
// uploadPDF but with application/json. Used by the Backup -> "Save to Drive" button.
export async function uploadJSON(
  fileName: string,
  jsonString: string,
  folderId: string | null
): Promise<{ id?: string; name?: string; webViewLink?: string }> {
  if (!accessToken) throw new Error('Not connected to Google Drive');

  const metadata = {
    name: fileName,
    mimeType: 'application/json',
    parents: folderId ? [folderId] : [],
  };

  const boundary = '---gstbiller-json-' + Date.now();
  const body =
    `--${boundary}\r\n` +
    'Content-Type: application/json; charset=UTF-8\r\n\r\n' +
    JSON.stringify(metadata) + '\r\n' +
    `--${boundary}\r\n` +
    'Content-Type: application/json; charset=UTF-8\r\n\r\n' +
    jsonString + '\r\n' +
    `--${boundary}--`;

  const res = await fetch(
    'https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id,name,webViewLink',
    {
      method: 'POST',
      headers: {
        Authorization: `Bearer ${accessToken}`,
        'Content-Type': `multipart/related; boundary=${boundary}`,
      },
      body,
    }
  );

  if (!res.ok) {
    const err = await res.json().catch(() => ({}));
    throw new Error(err.error?.message || 'JSON upload failed');
  }
  return await res.json();
}
