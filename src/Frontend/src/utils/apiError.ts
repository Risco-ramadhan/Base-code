import axios from 'axios'

interface ApiErrorPayload {
  message?: string
  traceId?: string | null
  errorCode?: string | null
}

/**
 * Extracts a user-facing error message (plus optional TraceId) from an unknown Axios/runtime error.
 */
export function getApiErrorMessage(err: unknown, fallback = 'An unexpected error occurred.'): string {
  if (axios.isAxiosError<ApiErrorPayload>(err)) {
    const msg = err.response?.data?.message
    const traceId = err.response?.data?.traceId
    if (msg) {
      return traceId ? `${msg} (Ref: ${traceId})` : msg
    }
    if (err.response?.status === 429) {
      return 'Too many requests. Please wait a moment and try again.'
    }
    if (err.message) return err.message
  }
  if (err instanceof Error && err.message) {
    return err.message
  }
  return fallback
}
