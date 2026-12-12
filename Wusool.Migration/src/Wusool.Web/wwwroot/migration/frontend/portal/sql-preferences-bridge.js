// SQL-backed accessibility preferences for User Portal. No browser persistence.
// Uses the existing authenticated HTTP client and the server's concurrency contract.
const endpoint = '/users/me/accessibility-preferences';
let record = null;
let pendingSave = false;
const client = () => {
  if (typeof window.WusoolHttp?.request !== 'function') {
    throw new Error('The authenticated user HTTP client is unavailable.');
  }
  return window.WusoolHttp;
};
const assertRecord = value => {
  if (!value || typeof value.exists !== 'boolean' || !value.settings ||
      !['normal', 'large', 'xlarge'].includes(value.settings.size) ||
      !['contrast','motion','focus','magnify'].every(k => typeof value.settings[k] === 'boolean') ||
      (value.exists && !/^[0-9a-f]{8}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{4}-?[0-9a-f]{12}$/i.test(value.version || ''))) {
    throw new Error('Invalid accessibility preferences received from SQL Server.');
  }
  return value;
};
async function initialize() {
  // The server always decides which authenticated user owns these preferences.
  const response = await client().request(endpoint);
  record = assertRecord(response);
  return record.settings;
}
function accessibility() {
  if (!record) throw new Error('Accessibility preferences have not loaded from SQL Server.');
  return Object.freeze({...record.settings});
}
async function saveAccessibility(draft) {
  if (pendingSave) throw new Error('A preferences save is already in progress.');
  if (!record) throw new Error('Reload accessibility preferences before saving.');
  if (!draft || !['normal','large','xlarge'].includes(draft.size) ||
      !['contrast','motion','focus','magnify'].every(k => typeof draft[k] === 'boolean')) {
    throw new Error('Invalid accessibility settings.');
  }
  pendingSave = true;
  try {
    const headers = record.exists
      ? {'If-Match': '"' + record.version.replaceAll('-','') + '"'}
      : {'If-None-Match': '*'};
    const body = {size:draft.size, contrast:draft.contrast, motion:draft.motion,
      focus:draft.focus, magnify:draft.magnify};
    const response = await client().request(endpoint,{method:'PUT',headers,body});
    record = assertRecord(response);
    return accessibility();
  } catch (e) {
    // A rejected or uncertain write must not appear saved. Reload before retry.
    record = null;
    throw e;
  } finally {
    pendingSave = false;
  }
}
// Do not overwrite another implementation, such as a newer application integration.
if (!window.WusoolUserPreferences) {
  window.WusoolUserPreferences = Object.freeze({initialize, accessibility, saveAccessibility});
}
