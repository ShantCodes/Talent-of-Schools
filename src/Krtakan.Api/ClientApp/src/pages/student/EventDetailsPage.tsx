import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import {
  AlertCircle, ArrowLeft, CalendarDays, Download,
  ExternalLink, FileText, Image as ImageIcon, LoaderCircle, QrCode, Share2, UserRound
} from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { useI18n } from '../../i18n/I18nContext';
import { eventsApi, findById, participantsApi, usersApi } from '../../lib/endpoints';
import type { EventItem, MyParticipantResult } from '../../lib/endpoints';
import {
  Alert, Button, Modal, errorText, formatDate, useLoaded
} from '../../components/ui';
import { SignUpModal, isBirthDateEligible } from './EventsPage';
import { getMediaPreview } from '../../lib/api';

function SubmissionMedia({ mediaId }: { mediaId: number | null }) {
  const [media, setMedia] = useState<{ url: string; type: string } | null>(null);
  const [loading, setLoading] = useState(Boolean(mediaId));
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let active = true;
    let objectUrl: string | null = null;
    if (!mediaId) {
      setMedia(null);
      setLoading(false);
      return;
    }
    setLoading(true);
    setFailed(false);
    getMediaPreview(mediaId)
      .then(result => {
        if (!active) { URL.revokeObjectURL(result.url); return; }
        objectUrl = result.url;
        setMedia(result);
      })
      .catch(() => { if (active) setFailed(true); })
      .finally(() => { if (active) setLoading(false); });
    return () => {
      active = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [mediaId]);

  if (!mediaId) return <p className="mt-3 text-sm text-fg-muted">No file attached.</p>;
  if (loading) return <div className="mt-3 flex items-center gap-2 text-sm text-fg-muted"><LoaderCircle className="h-4 w-4 animate-spin" />Loading your submission…</div>;
  if (failed || !media) return <p className="mt-3 text-sm text-danger">Could not load your submitted file.</p>;

  return (
    <div className="mt-3 overflow-hidden rounded-lg border border-line bg-surface">
      {media.type.startsWith('video/') ? (
        <video className="max-h-[480px] w-full bg-black" src={media.url} controls playsInline preload="metadata">Your browser cannot play this video.</video>
      ) : media.type.startsWith('image/') ? (
        <a href={media.url} target="_blank" rel="noreferrer" aria-label="Open submitted image">
          <img src={media.url} alt="Your submitted document" className="max-h-[480px] w-full object-contain" />
        </a>
      ) : media.type === 'application/pdf' ? (
        <iframe src={media.url} title="Your submitted document" className="h-[480px] w-full" />
      ) : (
        <a href={media.url} target="_blank" rel="noreferrer" className="flex items-center gap-2 p-4 text-sm font-medium text-primary hover:underline">
          <FileText className="h-5 w-5" /> Open your submitted file
        </a>
      )}
      <div className="border-t border-line px-3 py-2">
        <a href={media.url} download className="inline-flex items-center gap-2 text-xs font-medium text-primary hover:underline">
          <Download className="h-3.5 w-3.5" /> Download submission
        </a>
      </div>
    </div>
  );
}

function ProfileValue({ label, value }: { label: string; value?: string | number | null }) {
  const { t } = useI18n();
  const missing = value === null || value === undefined || String(value).trim() === '';
  return (
    <div className="flex items-start justify-between gap-3 border-b border-line py-2 last:border-0">
      <dt className="text-sm text-fg-muted">{label}</dt>
      {missing
        ? <dd className="text-end text-xs font-semibold text-danger">{t('eventDetails.missing')}</dd>
        : <dd className="break-all text-end text-sm font-medium text-fg">{value}</dd>}
    </div>
  );
}

export function EventDetailsPage() {
  const { id } = useParams();
  const eventId = Number(id);
  const { t } = useI18n();
  const { user, hasRole } = useAuth();
  const isStudent = hasRole('Student');
  const { data: event, loading, error } = useLoaded<EventItem>(
    () => Number.isSafeInteger(eventId) && eventId > 0
      ? findById(eventsApi.list, eventId)
      : Promise.resolve(null),
    [eventId]
  );
  const [joining, setJoining] = useState(false);
  const [descriptionExpanded, setDescriptionExpanded] = useState(false);
  const [shareNotice, setShareNotice] = useState('');
  const [shareError, setShareError] = useState('');
  const [qrOpen, setQrOpen] = useState(false);
  const [qrError, setQrError] = useState('');
  const [profilePicture, setProfilePicture] = useState<string | null>(null);
  const [pictureFailed, setPictureFailed] = useState(false);
  const [myResults, setMyResults] = useState<MyParticipantResult[]>([]);
  const [resultsLoading, setResultsLoading] = useState(false);
  const [resultsError, setResultsError] = useState('');
  const [resultsRefresh, setResultsRefresh] = useState(0);

  useEffect(() => {
    setDescriptionExpanded(false);
  }, [event?.id]);

  useEffect(() => {
    let objectUrl: string | null = null;
    let active = true;
    if (!user?.profilePictureMediaId) {
      setProfilePicture(user?.profilePictureUrl ?? null);
      return () => { active = false; };
    }
    usersApi.getProfilePicture(user.profilePictureMediaId)
      .then(blob => {
        if (!active) return;
        objectUrl = URL.createObjectURL(blob);
        setProfilePicture(objectUrl);
      })
      .catch(() => { if (active) setProfilePicture(user.profilePictureUrl ?? null); });
    return () => {
      active = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [user?.profilePictureMediaId, user?.profilePictureUrl]);

  useEffect(() => {
    let active = true;
    if (!event?.id || !isStudent) {
      setMyResults([]);
      return () => { active = false; };
    }
    setResultsLoading(true);
    setResultsError('');
    participantsApi.myResults(event.id)
      .then(results => { if (active) setMyResults(results); })
      .catch(err => { if (active) setResultsError(errorText(err)); })
      .finally(() => { if (active) setResultsLoading(false); });
    return () => { active = false; };
  }, [event?.id, isStudent, resultsRefresh]);

  const eventUrl = typeof window !== 'undefined' ? window.location.href : '';
  const statusEnded = event ? Date.now() > new Date(event.endDate).getTime() : false;
  const eligible = event ? isBirthDateEligible(event, user?.birthDate) : false;
  const canSignUp = isStudent && !statusEnded && eligible;

  async function copyEventUrl() {
    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(eventUrl);
      } else {
        const input = document.createElement('textarea');
        input.value = eventUrl;
        input.style.position = 'fixed';
        input.style.opacity = '0';
        document.body.appendChild(input);
        input.select();
        const copied = document.execCommand('copy');
        input.remove();
        if (!copied) throw new Error('Clipboard copy failed.');
      }
      setShareError('');
      setShareNotice(t('eventDetails.linkCopied'));
    } catch {
      setShareNotice('');
      setShareError(t('eventDetails.clipboardFailed'));
    }
  }

  async function downloadQrCode() {
    setQrError('');
    try {
      const imageUrl = `https://api.qrserver.com/v1/create-qr-code/?format=png&size=640x640&margin=16&data=${encodeURIComponent(eventUrl)}`;
      const response = await fetch(imageUrl);
      if (!response.ok) throw new Error('QR code image could not be generated.');
      const blob = await response.blob();
      const objectUrl = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = objectUrl;
      anchor.download = `event-${event?.id ?? 'page'}-qr.png`;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(objectUrl);
    } catch (error) {
      setQrError(errorText(error));
    }
  }

  if (loading) {
    return <main className="mx-auto max-w-6xl p-4 sm:p-6"><p className="text-sm text-fg-muted">{t('eventDetails.loading')}</p></main>;
  }
  if (error || !event) {
    return (
      <main className="mx-auto max-w-6xl p-4 sm:p-6">
        <Alert message={error || t('common.notFound')} />
        <Link to="/events" className="inline-flex items-center gap-2 text-sm text-primary hover:underline"><ArrowLeft className="h-4 w-4" />{t('studentEvents.title')}</Link>
      </main>
    );
  }

  const profileComplete = Boolean(
    user?.name?.trim() && user?.lastName?.trim() && user?.email?.trim() &&
    user?.phoneNumber?.trim() && user?.birthDate && user?.schoolName?.trim() &&
    user?.grade != null && (user?.profilePictureMediaId || user?.profilePictureUrl)
  );

  return (
    <main className="mx-auto max-w-6xl p-4 sm:p-6">
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
        <div className="flex min-w-0 flex-wrap items-center gap-2 text-sm">
          <Link to="/events" className="text-fg-muted hover:text-primary hover:underline">{t('studentEvents.title')}</Link>
          <span className="text-fg-subtle">/</span>
          <span className="max-w-[min(60vw,32rem)] truncate font-medium text-fg">{event.name}</span>
        </div>
        <div className="flex items-start gap-2">
          <div className="flex flex-col items-end gap-2">
            <Button small variant="secondary" icon={Share2} onClick={copyEventUrl}>{t('eventDetails.share')}</Button>
            <div className="w-full">
              <Alert message={shareNotice} kind="success" onClose={() => setShareNotice('')} />
              <Alert message={shareError} onClose={() => setShareError('')} />
            </div>
          </div>
          <Button small variant="secondary" icon={QrCode} onClick={() => { setQrError(''); setQrOpen(true); }}>{t('eventDetails.qrCode')}</Button>
        </div>
      </div>

      <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
        <section className="min-w-0 rounded-2xl border border-line bg-surface p-5 shadow-sm sm:p-7">
          <div className="mb-4 flex items-center gap-2 text-sm text-fg-muted">
            <CalendarDays className="h-4 w-4" />
            <span>{formatDate(event.startDate)} – {formatDate(event.endDate)}</span>
          </div>
          <h1 className="text-2xl font-bold text-fg sm:text-3xl">{event.name}</h1>
          <div
            className="mt-6 break-words whitespace-pre-wrap text-sm leading-7 text-fg-muted"
            style={descriptionExpanded ? undefined : { maxHeight: '17.5rem', overflow: 'hidden' }}
          >
            {event.description || t('eventDetails.noDescription')}
          </div>
          {Boolean(event.description) && (
            <button
              type="button"
              onClick={() => setDescriptionExpanded(value => !value)}
              className="mt-2 text-sm font-semibold text-primary hover:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary"
              aria-expanded={descriptionExpanded}
            >
              {descriptionExpanded ? t('eventDetails.readLess') : t('eventDetails.readMore')}
            </button>
          )}
          {(event.minBirthDate || event.maxBirthDate) && (
            <div className="mt-6 rounded-xl bg-surface-muted p-4">
              <h2 className="text-sm font-semibold text-fg">{t('eventDetails.ageEligibility')}</h2>
              <p className="mt-1 text-sm text-fg-muted">
                Birth date must be between {event.minBirthDate ? formatDate(event.minBirthDate) : t('eventDetails.anyDate')} and {event.maxBirthDate ? formatDate(event.maxBirthDate) : t('eventDetails.anyDate')}.
              </p>
            </div>
          )}
          {hasRole('Student') && (
            <section className="mt-8 border-t border-line pt-6">
              <h2 className="mb-4 text-lg font-semibold text-fg">{t('studentEvents.mySubmission')}</h2>
              {resultsLoading && <p className="text-sm text-fg-muted">{t('eventDetails.loading')}</p>}
              {resultsError && <Alert message={resultsError} />}
              {!resultsLoading && myResults.length === 0 && !resultsError && (
                <p className="text-sm text-fg-muted">{t('participants.results')}</p>
              )}
              <div className="space-y-3">
                {myResults.map(result => (
                  <div key={result.eventParticipantId} className="rounded-xl border border-line bg-surface-muted p-4">
                    <h3 className="font-semibold text-fg">{result.title}</h3>
                    <p className="mt-1 text-sm text-fg-muted">{t('common.author')}: {result.author}</p>
                    <SubmissionMedia mediaId={result.documentId} />
                    <div className="mt-3 grid grid-cols-2 gap-3 border-t border-line pt-3">
                      <div>
                        <p className="text-xs text-fg-muted">{t('participants.col.average')}</p>
                        <p className="mt-1 text-lg font-bold">{result.averageScore === null ? t('participants.results') : `${result.averageScore.toFixed(2)} / 5`}</p>
                      </div>
                      <div>
                        <p className="text-xs text-fg-muted">{t('participants.col.rank')}</p>
                        <p className="mt-1 text-lg font-bold">{result.rank === null ? '—' : `#${result.rank}`}</p>
                      </div>
                    </div>
                  </div>
                ))}
              </div>
            </section>
          )}
        </section>

        <aside className="rounded-2xl border border-line bg-surface p-5 shadow-sm">
          <div className="mb-4 flex items-center gap-2">
            <UserRound className="h-5 w-5 text-primary" />
            <h2 className="text-lg font-semibold text-fg">{t('eventDetails.profile')}</h2>
          </div>
          <div className="mb-5 flex flex-col items-center">
            <div className="h-24 w-24 overflow-hidden rounded-full border border-line bg-primary-soft">
              {profilePicture && !pictureFailed
                ? <img src={profilePicture} alt="Your profile" className="h-full w-full object-cover" onError={() => setPictureFailed(true)} />
                : <div className="flex h-full w-full items-center justify-center text-primary"><ImageIcon className="h-8 w-8" /></div>}
            </div>
            {(!profilePicture || pictureFailed) && <p className="mt-2 text-xs font-semibold text-danger">{t('eventDetails.pictureMissing')}</p>}
            <p className="mt-2 text-center font-semibold text-fg">{user?.fullName || 'Your profile'}</p>
          </div>
          <dl className="divide-y divide-line">
            <ProfileValue label={t('eventDetails.firstName')} value={user?.name} />
            <ProfileValue label={t('eventDetails.lastName')} value={user?.lastName} />
            <ProfileValue label={t('eventDetails.email')} value={user?.email} />
            <ProfileValue label={t('eventDetails.phone')} value={user?.phoneNumber} />
            <ProfileValue label={t('eventDetails.birthDate')} value={user?.birthDate ? formatDate(user.birthDate) : null} />
            <ProfileValue label={t('eventDetails.school')} value={user?.schoolName} />
            <ProfileValue label={t('eventDetails.grade')} value={user?.grade} />
          </dl>
          {!profileComplete && (
            <div className="mt-4 flex items-start gap-2 rounded-lg border border-danger/30 bg-danger-soft p-3 text-xs text-danger">
              <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" />
              <span>{t('eventDetails.profileIncomplete')}</span>
            </div>
          )}
          <Link to="/account" className="mt-4 inline-flex w-full items-center justify-center gap-2 rounded-lg border border-line-strong px-3 py-2 text-sm font-medium text-fg hover:bg-surface-muted">
            {t('eventDetails.completeProfile')} <ExternalLink className="h-3.5 w-3.5" />
          </Link>

          {hasRole('Student') && (
            <div className="mt-5 border-t border-line pt-5">
              {statusEnded ? (
                <p className="mb-3 text-sm text-fg-muted">{t('eventDetails.registrationClosed')}</p>
              ) : !eligible ? (
                <p className="mb-3 text-sm text-danger">{t('eventDetails.ageIneligible')}</p>
              ) : null}
              <Button className="w-full" disabled={!canSignUp} onClick={() => setJoining(true)}>
                {t('eventDetails.signUp')}
              </Button>
              {!profileComplete && canSignUp && <p className="mt-2 text-center text-xs text-danger">{t('eventDetails.profileIncomplete')}</p>}
            </div>
          )}
        </aside>
      </div>

      {joining && (
        <SignUpModal
          event={event}
          onClose={() => setJoining(false)}
          onDone={() => { setJoining(false); setResultsRefresh(value => value + 1); }}
        />
      )}
      {qrOpen && (
        <Modal title={t('eventDetails.qrTitle')} onClose={() => setQrOpen(false)}>
          <div className="flex flex-col items-center">
            <img
              src={`https://api.qrserver.com/v1/create-qr-code/?format=png&size=320x320&margin=12&data=${encodeURIComponent(eventUrl)}`}
              alt="QR code for this event"
              className="h-64 w-64 max-w-full rounded-lg bg-white p-2"
            />
            <p className="mt-3 break-all text-center text-xs text-fg-muted">{eventUrl}</p>
            {qrError && <div className="mt-3 w-full"><Alert message={qrError} /></div>}
            <Button className="mt-4 w-full" icon={Download} onClick={downloadQrCode}>{t('eventDetails.downloadPng')}</Button>
          </div>
        </Modal>
      )}
    </main>
  );
}
