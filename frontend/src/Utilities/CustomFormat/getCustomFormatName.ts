import { CustomFormat } from 'Settings/CustomFormats/CustomFormats/useCustomFormats';

export default function getCustomFormatName({
  name,
  displayName,
}: Pick<CustomFormat, 'name' | 'displayName'>) {
  return displayName || name;
}
