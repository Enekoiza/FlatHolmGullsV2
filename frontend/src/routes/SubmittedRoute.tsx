import { Link, useNavigate } from 'react-router-dom';
import { PageMeta } from '../components/PageMeta';
import { PageHeader } from '../components/PageHeader';
import { SubmittedPage } from '../pages/SubmittedPage';
import { setCarriedObserver } from '../services/carried-observer';
import { getSubmittedBatch } from '../services/submitted-batch';

export function SubmittedRoute() {
  const navigate = useNavigate();
  const batch = getSubmittedBatch();

  const recordMore = () => {
    if (batch) setCarriedObserver({ observer: batch.observer, email: batch.email });
    void navigate('/', { state: { recordMore: true } });
  };

  return (
    <>
      <PageMeta title="Sightings saved" path="/submitted" noindex />
      {batch ? (
        <SubmittedPage batch={batch} onRecordMore={recordMore} />
      ) : (
        <PageHeader
          title="Sightings saved"
          description="There is nothing to show here. The summary is only kept until the page is reloaded; anything you saved is on each gull’s record."
          actions={
            <Link to="/" className="font-semibold text-teal underline">
              Record a sighting
            </Link>
          }
        />
      )}
    </>
  );
}
