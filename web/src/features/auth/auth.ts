import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError, unwrap } from '../../api/client'
import type { Me } from '../../api/types'

const meKey = ['me'] as const

/** The signed-in user, or null when nobody is signed in (401 is an answer here, not an error). */
export function useMe() {
  return useQuery({
    queryKey: meKey,
    queryFn: async ({ signal }): Promise<Me | null> => {
      const result = await api.GET('/api/v1/auth/me', { signal })
      if (result.response.status === 401) {
        return null
      }
      return unwrap(result)
    },
    staleTime: 60_000,
  })
}

export function useLogin() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async (credentials: { email: string; password: string }) =>
      unwrap(await api.POST('/api/v1/auth/login', { body: credentials })),
    onSuccess: (me) => {
      client.clear()
      client.setQueryData(meKey, me)
    },
  })
}

export function useDemoLogin() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async () => unwrap(await api.POST('/api/v1/auth/demo')),
    onSuccess: (me) => {
      client.clear()
      client.setQueryData(meKey, me)
    },
  })
}

export function useLogout() {
  const client = useQueryClient()
  return useMutation({
    mutationFn: async () => {
      const result = await api.POST('/api/v1/auth/logout')
      if (!result.response.ok && result.response.status !== 401) {
        throw new ApiError(result.response.status, result.error)
      }
    },
    onSettled: () => {
      client.clear()
      client.setQueryData(meKey, null)
    },
  })
}

export function useSignedOut() {
  const client = useQueryClient()
  return () => {
    client.setQueryData(meKey, null)
  }
}
