import { api, apiUrl, buildHeaders, json, uploadWithProgress } from './api'
import type { PagedResult, RegisterRequest, RegisterResult, Role, School, User } from '../features/auth/types'
import { authStore } from '../features/auth/authStore';

export type EventItem = {
  id: number;
  name: string;
  description: string;
  startDate: string;
  endDate: string;
  minBirthDate: string | null;
  maxBirthDate: string | null;
  title: string | null;
  author: string | null;
  averageScore: number;
  rank: number;
  isOnline: boolean;
}
export type EventInput = Pick<EventItem, 'name' | 'description' | 'startDate' | 'endDate' | 'minBirthDate' | 'maxBirthDate' | 'isOnline'>

export type Participant = {
  id: number;
  title: string;
  author: string;
  userId: number;
  eventId: number;
  documentId: number | null;
  grade: number | null;
  musicSheetId: number | null;
  fullName?: string | null;
  email?: string | null;
  school: string | null;
  score: number | null;
  birthDate: string | null;
}

export type ParticipantResult = {
  title: string;
  author: string;
  userName: string;
  userLastName: string;
  school: string | null;
  profilePictureId: number | null;
  averageScore: number;
}

export type MyParticipantResult = {
  eventParticipantId: number;
  documentId: number | null;
  rank: number | null;
  title: string;
  author: string;
  userName: string;
  userLastName: string;
  school: string | null;
  profilePictureId: number | null;
  averageScore: number | null;
}

const paged = (pageNumber: number, pageSize: number) => `pageNumber=${pageNumber}&pageSize=${pageSize}`

// The API has no "get by id" endpoints, so single items are looked up in the full list.
export async function findById<T extends { id: number }>(list: (pageNumber: number, pageSize: number) => Promise<PagedResult<T>>, id: number) {
  const result = await list(1, 1000)
  return result.items.find(item => item.id === id) ?? null
}

export const eventsApi = {
  list: (pageNumber = 1, pageSize = 10) => api<PagedResult<EventItem>>(`/api/events?${paged(pageNumber, pageSize)}`),
  create: (input: EventInput) => api<EventItem>('/api/events', json('POST', input)),
  update: (id: number, input: EventInput) => api(`/api/events/${id}`, json('PUT', input)),
  remove: (id: number) => api(`/api/events/${id}`, { method: 'DELETE' }),
}

export const participantsApi = {
  byEvent: (
    eventId: number,
    pageNumber = 1,
    pageSize = 10,
    schoolIds: number[] = [],
    search = '',
    ageSort = 0
  ) => {
    const params = new URLSearchParams(paged(pageNumber, pageSize));

    schoolIds.forEach(id => params.append('schoolIds', String(id)));
    if (search) params.set('search', search);
    if (ageSort) params.set('ageSort', String(ageSort));

    return api<PagedResult<Participant>>(
      `/api/EventParticipant/event/${eventId}/details?${params.toString()}`
    );
  },
  signUp: (eventId: number, title: string, author: string, grade: number, file?: File | null, musicSheet?: File | null, onProgress?: (percent: number) => void) => {
    const form = new FormData()
    form.append('Title', title)
    form.append('Author', author)
    form.append('EventId', String(eventId))
    form.append('Grade', String(grade))
    if (file) form.append('File', file)
    if (musicSheet) form.append('MusicSheet', musicSheet)
    return onProgress
      ? uploadWithProgress<Participant>('/api/EventParticipant/signup', form, onProgress)
      : api<Participant>('/api/EventParticipant/signup', { method: 'POST', body: form })
  },
  update: (id: number, title: string, author: string, documentId: number | null) =>
    api(`/api/EventParticipant/${id}`, json('PUT', { title, author, documentId })),
  remove: (id: number) => api(`/api/EventParticipant/${id}`, { method: 'DELETE' }),
  results: (eventId: number) => api<ParticipantResult[]>(`/results/${eventId}`),
  myResults: (eventId: number) => api<MyParticipantResult[]>(`/api/EventParticipant/event/${eventId}/my-results`),
  adminSignupUser: (userId: number, input: FormData) =>
    api(`/adminsignupuser?userId=${userId}`, {
      method: 'POST',
      body: input,
    }),
}

export const scoringApi = {
  score: (input: { eventParticipantId: number; jurorId: number; eventId: number; score: number }) =>
    api('/api/Scoring', json('POST', { ...input, performanceId: null })),
  update: (participantId: number, eventId: number, score: number) =>
    api(`/api/Scoring/${eventId}/${participantId}`, json('PUT', { score })),
}

export type UserFilter = 'all' | 'pending' | 'approved'
const userListPath: Record<UserFilter, string> = {
  all: '/api/users/GetAllUsers',
  pending: '/api/users/pending',
  approved: '/api/users/GetApprovedUsers',
}

export const usersApi = {
  list: (filter: UserFilter, pageNumber = 1, pageSize = 10) => api<PagedResult<User>>(`${userListPath[filter]}?${paged(pageNumber, pageSize)}`),
  search: (input: string, pageNumber = 1, pageSize = 10) =>
    api<PagedResult<User>>(
      `/api/users/search?input=${encodeURIComponent(input)}&${paged(pageNumber, pageSize)}`
    ),
  // There is no admin "create user" endpoint, so new users go through public registration and are then approved.
  create: (input: RegisterRequest) => api<RegisterResult>('/api/auth/register', json('POST', input)),
  approve: (id: number, isApproved: boolean) => api<User>(`/api/users/${id}/approve?isApproved=${isApproved}`, { method: 'PATCH' }),
  setRoles: (id: number, roleIds: number[]) => api<User>(`/api/users/${id}/role`, json('PATCH', roleIds)),
  remove: (id: number) => api(`/api/users/${id}`, { method: 'DELETE' }),
  setPassword: (email: string, password: string) => api('/api/adminchangepassword', json('PATCH', { username: email, password })),
  updateProfile: (input: FormData) =>
    api<User>('/api/users/updateProfile', {
      method: 'POST',
      body: input,
    }),
  getProfilePicture: async (mediaId: number): Promise<Blob> => {
    const response = await fetch(apiUrl(`/api/media/download/${mediaId}`), {
      headers: buildHeaders({}, authStore.getToken()),
    });

    if (!response.ok) {
      throw new Error('Failed to fetch profile picture');
    }

    return response.blob();
  },
}

export const rolesApi = {
  list: (pageNumber = 1, pageSize = 10) => api<PagedResult<Role>>(`/api/roles?${paged(pageNumber, pageSize)}`),
  create: (name: string) => api('/api/roles', json('POST', { id: 0, name })),
  update: (id: number, name: string) => api(`/api/roles/${id}`, json('PUT', { id, name })),
  remove: (id: number) => api(`/api/roles/${id}`, { method: 'DELETE' }),
}

export const schoolsApi = {
  list: (pageNumber = 1, pageSize = 10) => api<PagedResult<School>>(`/api/schools?${paged(pageNumber, pageSize)}`),
  create: (name: string) => api('/api/schools', json('POST', { id: 0, name })),
  update: (id: number, name: string) => api(`/api/schools/${id}`, json('PUT', { id, name })),
  remove: (id: number) => api(`/api/schools/${id}`, { method: 'DELETE' }),
}
