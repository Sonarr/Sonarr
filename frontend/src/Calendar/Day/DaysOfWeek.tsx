import React from 'react';
import { useCalendarOption } from 'Calendar/calendarOptionsStore';
import * as calendarViews from 'Calendar/calendarViews';
import { useCalendarDates } from 'Calendar/useCalendar';
import useTodaysDate from 'Calendar/useTodaysDate';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import DayOfWeek from './DayOfWeek';
import styles from './DaysOfWeek.module.css';

function DaysOfWeek() {
  const view = useCalendarOption('view');
  const dates = useCalendarDates();
  const { calendarWeekColumnHeader, shortDateFormat, showRelativeDates } =
    useUiSettingsValues();

  const todaysDate = useTodaysDate();

  if (view === calendarViews.AGENDA) {
    return null;
  }

  const headerDates = view === calendarViews.MONTH ? dates.slice(0, 7) : dates;

  return (
    <div className={styles.daysOfWeek} aria-hidden={true}>
      {headerDates.map((date) => {
        return (
          <DayOfWeek
            key={date}
            date={date}
            view={view}
            isTodaysDate={date === todaysDate}
            calendarWeekColumnHeader={calendarWeekColumnHeader}
            shortDateFormat={shortDateFormat}
            showRelativeDates={showRelativeDates}
          />
        );
      })}
    </div>
  );
}

export default DaysOfWeek;
