'use strict';
// One cookie-authenticated transport. API errors never select the local adapter.
window.WusoolHttp = (() => {
  const config = window.WusoolApiConfig;
  const authErrors = new Set(window.WusoolConstants.authErrors);
  const etags = new Map();
  let epoch = 0,
    csrfToken = null,
    csrfPending = null;
  class ApiError extends Error {
    constructor(code, message, { status = 0, fields = {}, traceId = null } = {}) {
      super(message);
      this.name = 'ApiError';
      this.code = code;
      this.status = status;
      this.fields = fields;
      this.traceId = traceId;
    }
  }
  const error = (code, message, options) => new ApiError(code, message, options);
  function invalidate() {
    epoch++;
    etags.clear();
    csrfToken = null;
    csrfPending = null;
  }
  function url(path) {
    if (!path.startsWith('/') || path.startsWith('//') || path.includes('\\'))
      throw error('INVALID_ENDPOINT', 'Use a relative API endpoint path.');
    const selfRoutes = ["^/users/me/portal/catalog(?:\\?|$)", "^/users/me/portal/favorites(?:\\?|$)", "^/users/me/portal/favorites/[^/?]+/[^/?]+(?:\\?|$)", "^/users/me/portal/favorites/[^/?]+/[^/?]+(?:\\?|$)", "^/users/me/reviews(?:\\?|$)", "^/users/me/community\\-reviews(?:\\?|$)", "^/users/me/reviews(?:\\?|$)", "^/users/me/reviews/[^/?]+(?:\\?|$)", "^/users/me/reviews/[^/?]+(?:\\?|$)", "^/users/me/accessibility\\-reports(?:\\?|$)", "^/users/me/accessibility\\-reports(?:\\?|$)", "^/users/me/accessibility\\-reports/[^/?]+(?:\\?|$)", "^/users/me/accessibility\\-reports/[^/?]+(?:\\?|$)", "^/users/me/place\\-submissions(?:\\?|$)", "^/users/me/jobs(?:\\?|$)", "^/users/me/job\\-applications(?:\\?|$)", "^/users/me/recruitment/[^/?]+(?:\\?|$)", "^/users/me/recruitment/[^/?]+/[^/?]+/actions(?:\\?|$)", "^/users/me/jobs/[^/?]+/applications(?:\\?|$)", "^/users/me/profile(?:\\?|$)", "^/users/me/profile(?:\\?|$)", "^/users/me/profile(?:\\?|$)", "^/users/me/profile/cv(?:\\?|$)", "^/users/me/profile/cv(?:\\?|$)", "^/users/me/profile/cv/download(?:\\?|$)", "^/users/me/support\\-requests(?:\\?|$)", "^/users/me/support\\-requests/[^/?]+(?:\\?|$)", "^/users/me/support\\-requests(?:\\?|$)", "^/users/me/accessibility\\-preferences(?:\\?|$)", "^/users/me/accessibility\\-preferences(?:\\?|$)", "^/users/me/access\\-needs(?:\\?|$)", "^/users/me/access\\-needs(?:\\?|$)", "^/users/me/recommendations(?:\\?|$)", "^/users/me/branches/[^/?]+/hours(?:\\?|$)", "^/users/me/place\\-submissions(?:\\?|$)", "^/users/me/media(?:\\?|$)", "^/users/me/media/[^/?]+/download(?:\\?|$)"].map(pattern => new RegExp(pattern));
    if (/^\/users\/me\/(?:booking-availability|bookings\/[^/?]+\/tracking|notifications(?:\/[^/?]+\/read)?|saved-places(?:\/[^/?]+)?)(?:\?|$)/.test(path) || selfRoutes.some(rule => rule.test(path))) return '/user/actions/' + path.slice('/users/me/'.length);
    if (/^\/(?:places|organizations)(?:\/|\?|$)/.test(path)) return '/user/actions' + path;
    if (/^\/bookings(?:\/|\?|$)/.test(path)) return '/user/actions' + path;
    return config.baseUrl.replace(/\/$/, '') + path;
  }
  function commandUrl(path, method) {
    const target = url(path);
    if (!target.startsWith('/user/actions/')) return target;
    const suffix = {PUT:'save', PATCH:'edit', DELETE:'delete'}[method];
    return suffix ? target + '/' + suffix : target;
  }
  function assertNoCardData(value) {
    if (!value || typeof value !== 'object' || value instanceof FormData) return;
    for (const [key, item] of Object.entries(value)) {
      if (/^(?:cardNumber|pan|cvv|cardCvv|securityCode)$/i.test(key) && item)
        throw error(
          'UNSAFE_PAYMENT_DATA',
          'Use hosted checkout; card data must not enter this application.',
        );
      assertNoCardData(item);
    }
  }
  async function parse(response) {
    if (response.status === 204 || response.status === 205) return null;
    // json-only branch supports controlled test doubles; real responses use text.
    if (typeof response.text !== 'function') return response.json();
    const text = await response.text();
    if (!text.trim()) {
      if (response.ok)
        throw error('INVALID_RESPONSE', 'Expected a JSON response.', { status: response.status });
      return null;
    }
    try {
      return JSON.parse(text);
    } catch {
      if (!response.ok) return null;
      throw error('INVALID_RESPONSE', 'The server returned a non-JSON response.', {
        status: response.status,
      });
    }
  }
  function responseError(response, problem) {
    const defaults = {
      400: 'VALIDATION_ERROR',
      401: 'UNAUTHENTICATED',
      403: 'FORBIDDEN',
      404: 'NOT_FOUND',
      409: 'CONFLICT',
      422: 'VALIDATION_ERROR',
      429: 'RATE_LIMITED',
    };
    const code =
      problem?.code ||
      problem?.extensions?.code ||
      problem?.error?.code ||
      defaults[response.status] ||
      'API_ERROR';
    const fields = problem?.errors || problem?.fields || {};
    return error(
      code,
      problem?.detail ||
        problem?.title ||
        problem?.error?.message ||
        problem?.message ||
        `Request failed (${response.status}).`,
      {
        status: response.status,
        fields,
        traceId: problem?.traceId || problem?.extensions?.traceId || null,
      },
    );
  }
  async function send(
    path,
    { method = 'GET', body, headers = {}, signal, timeoutMs = config.timeoutMs || 15000 } = {},
  ) {
    const controller = new AbortController(),
      startEpoch = epoch;
    let timedOut = false;
    const abort = () => controller.abort(signal?.reason);
    if (signal?.aborted) abort();
    else signal?.addEventListener('abort', abort, { once: true });
    const timer = setTimeout(() => {
      timedOut = true;
      controller.abort();
    }, timeoutMs);
    try {
      const multipart = body instanceof FormData;
      assertNoCardData(body);
      const response = await fetch(commandUrl(path, method), {
        method: url(path).startsWith('/user/actions/') && ['PUT','PATCH','DELETE'].includes(method) ? 'POST' : method,
        credentials: config.credentials || 'include',
        signal: controller.signal,
        headers: {
          Accept: 'application/json',
          ...(!['GET', 'HEAD', 'OPTIONS'].includes(method) && etags.has(url(path))
            ? { 'If-Match': etags.get(url(path)) }
            : {}),
          ...(!multipart && body !== undefined ? { 'Content-Type': 'application/json' } : {}),
          ...headers,
        },
        ...(body !== undefined ? { body: multipart ? body : JSON.stringify(body) } : {}),
      });
      const result = await parse(response);
      if (!response.ok) throw responseError(response, result);
      if (startEpoch !== epoch)
        throw error(
          'STALE_SESSION',
          'The account changed while the request was running. Reload the current account data.',
        );
      const etag = response.headers?.get?.('ETag');
      if (etag && !etag.startsWith('W/')) etags.set(url(path), etag);
      return result;
    } catch (cause) {
      if (cause instanceof ApiError) throw cause;
      if (controller.signal.aborted)
        throw error(
          timedOut ? 'TIMEOUT' : 'REQUEST_CANCELLED',
          timedOut
            ? 'The request timed out. Your input is preserved.'
            : 'The request was cancelled.',
        );
      throw error('NETWORK_ERROR', 'Unable to connect. Your input is preserved; try again.');
    } finally {
      clearTimeout(timer);
      signal?.removeEventListener('abort', abort);
    }
  }
  async function antiforgery() {
    if (csrfToken) return csrfToken;
    if (!csrfPending) {
      const startEpoch = epoch;
      csrfPending = send(config.antiforgery?.path || '/auth/antiforgery')
        .then((result) => {
          if (startEpoch !== epoch)
            throw error('STALE_SESSION', 'Account changed while preparing the request.');
          if (typeof result?.requestToken !== 'string' || !result.requestToken)
            throw error(
              'ANTIFORGERY_UNAVAILABLE',
              'The backend did not provide an antiforgery token.',
            );
          csrfToken = result.requestToken;
          return csrfToken;
        })
        .finally(() => {
          if (startEpoch === epoch) csrfPending = null;
        });
    }
    return csrfPending;
  }
  // Share only identical overlapping ordinary GETs in this browser document.
  // Never persist responses or coalesce writes, conditional requests, or cancellations.
  const inflightReads = new Map();
  let readGeneration = 0;
  function request(path, options = {}) {
    const method = (options.method || 'GET').toUpperCase();
    const plainGet = method === 'GET' && Object.keys(options).every(k => k === 'method');
    if (!plainGet) {
      if (!['GET','HEAD','OPTIONS'].includes(method)) {
        readGeneration++;
        return requestCore(path, options).finally(() => { readGeneration++; });
      }
      return requestCore(path, options);
    }
    const target = url(path);
    const key = epoch + ':' + readGeneration + ':' + target;
    const existing = inflightReads.get(key);
    if (existing) return existing.then(value => structuredClone(value));
    const pending = requestCore(path, options);
    inflightReads.set(key, pending);
    void pending.finally(() => {
      if (inflightReads.get(key) === pending) inflightReads.delete(key);
    }).catch(() => {});
    return pending.then(value => structuredClone(value));
  }
  async function requestCore(path, options = {}) {
    const method = (options.method || 'GET').toUpperCase();
    let headers = { ...options.headers };
    if (!['GET', 'HEAD', 'OPTIONS'].includes(method) && config.antiforgery?.enabled !== false) {
      headers[config.antiforgery?.headerName || 'X-CSRF-TOKEN'] = await antiforgery();
    }
    try {
      return await send(path, { ...options, method, headers });
    } catch (e) {
      if (authErrors.has(e.code)) invalidate();
      throw e;
    }
  }
  return Object.freeze({
    request,
    invalidate,
    ApiError,
    get epoch() {
      return epoch;
    },
  });
})();
