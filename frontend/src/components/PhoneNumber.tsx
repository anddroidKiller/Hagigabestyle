import { Box } from '@mui/material';

type PhoneNumberProps = {
  value: string;
  href?: string;
};

export default function PhoneNumber({ value, href }: PhoneNumberProps) {
  return (
    <Box
      component={href ? 'a' : 'span'}
      href={href}
      dir="ltr"
      sx={{
        unicodeBidi: 'isolate',
        display: 'inline-block',
        color: 'inherit',
        textDecoration: 'none',
      }}
    >
      {value}
    </Box>
  );
}
