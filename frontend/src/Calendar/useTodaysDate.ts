import moment from 'moment-timezone';
import { useEffect, useState } from 'react';

function getTodaysDate() {
  return moment().startOf('day').toISOString();
}

export default function useTodaysDate() {
  const [todaysDate, setTodaysDate] = useState(getTodaysDate);

  useEffect(() => {
    let timeout: ReturnType<typeof setTimeout> | undefined = undefined;

    const update = () => {
      const now = moment();

      setTodaysDate(getTodaysDate());

      timeout = setTimeout(
        update,
        now.clone().add(1, 'day').startOf('day').diff(now)
      );
    };

    update();

    return () => {
      clearTimeout(timeout);
    };
  }, []);

  return todaysDate;
}
