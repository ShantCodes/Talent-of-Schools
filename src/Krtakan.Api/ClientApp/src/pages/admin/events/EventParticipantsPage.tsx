import { useCallback, useEffect, useState } from 'react';
import { useLocation, useParams } from 'react-router-dom';
import { Download, Trash2, Trophy, UsersRound } from 'lucide-react';
import { api, apiUrl, downloadMedia } from '../../../lib/api';
import { eventsApi, findById, participantsApi } from '../../../lib/endpoints';
import type { EventItem, Participant, ParticipantResult } from '../../../lib/endpoints';
import { useI18n } from '../../../i18n/I18nContext';
import { Alert, BackLink, Button, PageHeader, Pagination, Table, cell, errorText, useConfirm, useLoaded, usePaged } from '../../../components/ui';
import { UserAvatar } from '../../../components/Avatar';
import { useAuth } from '../../../context/AuthContext';
import { ImagePreview } from '../../../components/ImagePreview';

export function EventParticipantsPage() {
  const { t } = useI18n();
  const { user } = useAuth();
  const eventId = Number(useParams().id);
  const passed = (useLocation().state as { event?: EventItem } | null)?.event;
  const { data: event } = useLoaded(async () => passed ?? await findById(eventsApi.list, eventId), [eventId]);
  const [notice, setNotice] = useState('');
  const [confirmDialog, ask] = useConfirm();
  const { items, page, loading, error, setError, reload, setPageNumber } =
    usePaged((pageNumber: number) => participantsApi.byEvent(eventId, pageNumber), [eventId]);

  const [results, setResults] = useState<ParticipantResult[]>([]);
  const loadResults = useCallback(() => {
    participantsApi.results(eventId).then(setResults).catch(e => setError(errorText(e)));
  }, [eventId, setError]);
  useEffect(loadResults, [loadResults]);

  const studentName = (participant: Participant) => participant.fullName ?? t('participants.userFallback', { id: participant.userId });

  async function remove(participant: Participant) {
    const ok = await ask({
      title: t('participants.removeTitle'),
      message: t('participants.removeMessage', { title: participant.title, name: studentName(participant) }),
      confirmLabel: t('common.remove'),
      variant: 'danger',
      icon: Trash2,
    });
    if (!ok) return;
    try {
      await participantsApi.remove(participant.id);
      setNotice(t('participants.removed'));
      await reload();
      loadResults();
    } catch (e) {
      setError(`${errorText(e)} ${t('participants.removeHint')}`);
    }
  }

  async function download(participant: Participant) {
    try { await downloadMedia(participant.documentId!, `${participant.title || 'document'}`); }
    catch (e) { setError(errorText(e)); }
  }

  return (
    <>
      <BackLink to="/admin/events">{t('events.back')}</BackLink>
      <div className="mt-2">
        <PageHeader title={event?.name ?? t('participants.eventFallback', { id: eventId })} subtitle={t('participants.subtitle')} />
      </div>
      <Alert message={error} onClose={() => setError('')} />
      <Alert message={notice} kind="success" onClose={() => setNotice('')} />

      <h2 className="mb-3 flex items-center gap-2 text-lg font-semibold"><UsersRound className="h-5 w-5" aria-hidden />{t('participants.heading')}</h2>
      <Table headers={[t('common.profilePicture'), t('common.title'), t('common.author'), t('common.student'), 'Grade', t('common.document'), ...(event?.isOnline ? ['Music sheet'] : []), '']} empty={!loading && items.length === 0}>
        {items.map(participant => (
          <tr key={participant.id}>
            <td className={cell}>
              <div className="flex items-center gap-3">
                <UserAvatar user={participant} />

                <div className="min-w-0">
                  <div className="font-medium">{participant.fullName}</div>
                  <div className="text-xs text-fg-subtle break-all">{participant.email}</div>
                </div>
              </div>
            </td>
            <td className={`${cell} font-medium`}>{participant.title}</td>
            <td className={cell}>{participant.author}</td>
            <td className={cell}>
              <div>{studentName(participant)}</div>
              <div className="text-xs text-fg-subtle">{participant.email}</div>
            </td>
            <td className={cell}>{participant.grade ?? '—'}</td>
            <td className={cell}>
              {participant.documentId
                ? !event
                  ? <span className="text-fg-subtle">Loading preview…</span>
                  : event.isOnline
                    ? <VideoSubmissionPlayer mediaId={participant.documentId} />
                    : <ImagePreview mediaId={participant.documentId} />
                : <span className="text-fg-subtle">—</span>}
            </td>
            {event?.isOnline && <td className={cell}>{participant.musicSheetId ? <ImagePreview mediaId={participant.musicSheetId} /> : <span className="text-fg-subtle">—</span>}</td>}
            <td className={`${cell} text-end`}>
              <Button small variant="danger" icon={Trash2} onClick={() => remove(participant)}>{t('common.remove')}</Button>
            </td>
          </tr>
        ))}
      </Table>
      <Pagination page={page} onChange={setPageNumber} />

      <h2 className="mb-3 mt-10 flex items-center gap-2 text-lg font-semibold"><Trophy className="h-5 w-5" aria-hidden />{t('participants.results')}</h2>
      <Table headers={[t('participants.col.rank'), t('common.title'), t('common.author'), t('common.student'), t('participants.col.average')]} empty={results.length === 0}>
        {results.map((result, index) => (
          <tr key={`${result.title}-${index}`}>
            <td className={`${cell} font-bold`}>{index + 1}</td>
            <td className={cell}>{result.title}</td>
            <td className={cell}>{result.author}</td>
            <td className={cell}>{result.userName} {result.userLastName}</td>
            <td className={`${cell} font-semibold`}>{result.averageScore.toFixed(2)}</td>
          </tr>
        ))}
      </Table>
      {confirmDialog}
    </>
  );
}


function VideoSubmissionPlayer({ mediaId }: { mediaId: number }) {
  const [source, setSource] = useState('');
  const [error, setError] = useState('');
  const [expanded, setExpanded] = useState(false);

  useEffect(() => {
    let active = true;
    api<{ token: string }>(`/api/media/stream-token/${mediaId}`, { method: 'POST' })
      .then(({ token }) => {
        if (active) setSource(apiUrl(`/api/media/stream/${mediaId}?token=${encodeURIComponent(token)}`));
      })
      .catch(e => { if (active) setError(errorText(e)); });
    return () => { active = false; };
  }, [mediaId]);

  if (error) return <span className="text-sm text-danger">{error}</span>;
  if (!source) return <span className="text-sm text-fg-subtle">Preparing video…</span>;

  return (
    <div className={expanded ? 'relative w-72 max-w-full' : 'w-24'}>
      <video
        className={expanded
          ? 'h-40 w-72 max-w-full rounded-lg bg-black object-contain'
          : 'h-10 w-24 cursor-pointer rounded-xl bg-black object-cover'}
        controls={expanded}
        preload="metadata"
        playsInline
        src={source}
        onClick={() => { if (!expanded) setExpanded(true); }}
        aria-label={expanded ? 'Video submission player' : 'Open video submission'}
      />
      {expanded && (
        <button
          type="button"
          onClick={() => setExpanded(false)}
          className="absolute -right-2 -top-2 rounded-full bg-gray-900 p-1 text-white shadow hover:bg-gray-700"
          aria-label="Collapse video"
          title="Collapse video"
        >
          <span aria-hidden>×</span>
        </button>
      )}
    </div>
  );
}
