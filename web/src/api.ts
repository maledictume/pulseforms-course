export type Kind = 'SingleChoice' | 'MultipleChoice' | 'ShortText' | 'LongText' | 'Rating' | 'Date' | 'File';
export type Status = 'Draft' | 'Published' | 'Paused' | 'Closed' | 'Archived';
export type Visibility = 'OwnerOnly' | 'AfterSubmission' | 'Public' | 'AfterClose';
export type Choice = { id: string; text: string };
export type Question = { id: string; title: string; description: string; kind: Kind; required: boolean; choices: Choice[]; minSelections: number; maxSelections: number; maxLength: number; ratingMax: number; correctChoiceIds: string[]; points: number };
export type Definition = { title: string; description: string; questions: Question[]; requireLogin: boolean; listed: boolean; isQuiz: boolean; results: Visibility; closesAt: string | null; notifyOnVote: boolean; reportMinutes: number; thankYou: string; color: string };
export type Survey = { id: string; title: string; status: Status; responseCount: number; version: number; updatedAt: string; definition: Definition };
export type Summary = Omit<Survey, 'definition'>;
export type PublicSurvey = { id: string; title: string; status: Status; definition: Definition; isOpen: boolean; alreadySubmitted: boolean };
export type User = { id: string; login: string; role: string };
export type Answer = { questionId: string; choiceIds: string[]; text: string | null; fileId: string | null };
export type ResultQuestion = { id: string; title: string; kind: Kind; answered: number; choices: { id: string; text: string; count: number }[]; texts: string[]; ratingAverage: number | null; textsTotal: number; filesTotal: number; files: { id: string; name: string }[] };
export type Results = { surveyId: string; title: string; totalResponses: number; averageScore: number | null; questions: ResultQuestion[] };
export type Notice = { id: string; surveyId: string; title: string; message: string; kind: string; responseCount: number; createdAt: string; read: boolean; traceParent?: string | null; correlationId?: string | null };
export class ApiError extends Error { constructor(message: string, public status: number) { super(message); } }
export async function api<T>(path: string, options: RequestInit = {}): Promise<T> {
  const response = await fetch(path, { ...options, credentials: 'same-origin', headers: { ...(options.body instanceof FormData ? {} : { 'Content-Type': 'application/json' }), ...options.headers } });
  if (!response.ok) { const error = await response.json().catch(() => ({})); throw new ApiError(error.title || (response.status === 401 ? 'Войдите в аккаунт.' : response.status === 429 ? 'Слишком много запросов. Подождите минуту.' : 'Не удалось выполнить запрос. Проверьте подключение.'), response.status); }
  return response.status === 204 ? undefined as T : response.json();
}
export const post = <T>(path: string, value?: unknown) => api<T>(path, { method: 'POST', body: value === undefined ? undefined : JSON.stringify(value) });
export const newQuestion = (kind: Kind = 'SingleChoice'): Question => ({ id: crypto.randomUUID(), title: 'Вопрос без названия', description: '', kind, required: true, choices: ['Вариант 1', 'Вариант 2'].map(text => ({ id: crypto.randomUUID(), text })), minSelections: 1, maxSelections: 10, maxLength: 2000, ratingMax: 5, correctChoiceIds: [], points: 1 });
export const newDefinition = (): Definition => ({ title: 'Новый опрос', description: '', questions: [newQuestion()], requireLogin: false, listed: false, isQuiz: false, results: 'OwnerOnly', closesAt: null, notifyOnVote: true, reportMinutes: 60, thankYou: 'Спасибо! Ваш ответ сохранён.', color: '#28594f' });
export const statusName: Record<Status, string> = { Draft: 'Черновик', Published: 'Опубликован', Paused: 'На паузе', Closed: 'Завершён', Archived: 'В архиве' };
export const kindName: Record<Kind, string> = { SingleChoice: 'Один вариант', MultipleChoice: 'Несколько вариантов', ShortText: 'Короткий ответ', LongText: 'Развёрнутый ответ', Rating: 'Шкала оценки', Date: 'Дата', File: 'Загрузка файла' };
export const date = (value: string) => new Date(value).toLocaleDateString('ru-RU', { day: 'numeric', month: 'short' });
