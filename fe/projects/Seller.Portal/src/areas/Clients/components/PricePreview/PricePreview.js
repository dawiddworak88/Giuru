import React, { useContext, useEffect, useRef, useState } from "react";
import PropTypes from "prop-types";
import { toast } from "react-toastify";
import moment from "moment";
import {
    Autocomplete, Button, CircularProgress, FormControl, InputLabel, MenuItem, Paper, Select, Table, TableBody, TableCell,
    TableContainer, TableHead, TablePagination, TableRow, TextField
} from "@mui/material";
import { LocalizationProvider } from "@mui/x-date-pickers/LocalizationProvider";
import { DatePicker } from "@mui/x-date-pickers/DatePicker";
import { AdapterMoment } from "@mui/x-date-pickers/AdapterMoment";
import { Context } from "../../../../shared/stores/Store";
import KeyConstants from "../../../../shared/constants/KeyConstants";
import QueryStringSerializer from "../../../../shared/helpers/serializers/QueryStringSerializer";
import AuthenticationHelper from "../../../../shared/helpers/globals/AuthenticationHelper";

const PricePreview = (props) => {
    const [state, dispatch] = useContext(Context);
    const [client, setClient] = useState(null);
    const [category, setCategory] = useState(null);
    const [isOutlet, setIsOutlet] = useState(false);
    // What the date field shows, which may be half-typed, and the date the shown prices are for.
    const [pricingDateInput, setPricingDateInput] = useState(null);
    const [pricingDate, setPricingDate] = useState(null);
    const [searchTerm, setSearchTerm] = useState("");
    // Null until the answer for the picked Client and filters arrives, so prices for other conditions are never shown.
    const [preview, setPreview] = useState(null);
    const requestRef = useRef(null);

    const abortRequest = () => {
        if (requestRef.current) {
            requestRef.current.abort();
            requestRef.current = null;
        }
    };

    useEffect(() => abortRequest, []);

    // The filters are passed in rather than read from state: setState is asynchronous, so a handler that
    // sets a filter and then fetches would otherwise send the old value.
    const currentFilters = (changes) => ({ clientId: client?.id, category, isOutlet, pricingDate, ...changes });

    const fetchPrices = (filters, newPage) => {
        // Only the latest request may update the page, otherwise a slow answer could bring back stale prices.
        abortRequest();

        const controller = new AbortController();
        requestRef.current = controller;

        dispatch({ type: "SET_IS_LOADING", payload: true });

        const searchParameters = {
            clientId: filters.clientId,
            isOutlet: filters.isOutlet,
            pageIndex: newPage + 1,
            itemsPerPage: props.defaultItemsPerPage
        };

        // The serializer sends every property verbatim, so an empty one must not be there at all.
        if (searchTerm) {
            searchParameters.searchTerm = searchTerm;
        }

        if (filters.category) {
            searchParameters.categoryId = filters.category.id;
        }

        if (filters.pricingDate) {
            // The calendar date the user picked, without a timezone shift.
            searchParameters.pricingDate = filters.pricingDate.format("YYYY-MM-DD");
        }

        const requestOptions = {
            method: "GET",
            headers: { "Content-Type": "application/json", "X-Requested-With": "XMLHttpRequest" },
            signal: controller.signal
        };

        const url = props.searchApiUrl + "?" + QueryStringSerializer.serialize(searchParameters);

        return fetch(url, requestOptions)
            .then((response) => {
                if (controller.signal.aborted) {
                    return null;
                }

                AuthenticationHelper.HandleResponse(response);

                return response.json().then((jsonResponse) => {
                    if (controller.signal.aborted) {
                        return;
                    }

                    dispatch({ type: "SET_IS_LOADING", payload: false });

                    if (response.ok) {
                        setPreview({
                            pricesHidden: jsonResponse.pricesHidden,
                            items: jsonResponse.pagedItems.data,
                            total: jsonResponse.pagedItems.total,
                            page: newPage
                        });
                    } else {
                        toast.error(props.generalErrorMessage);
                    }
                });
            }).catch(() => {
                if (controller.signal.aborted) {
                    return;
                }

                dispatch({ type: "SET_IS_LOADING", payload: false });
                toast.error(props.generalErrorMessage);
            });
    };

    const handleClientChange = (event, newClient) => {
        setClient(newClient);
        setPreview(null);

        if (newClient) {
            fetchPrices(currentFilters({ clientId: newClient.id }), 0);
        } else {
            abortRequest();
            dispatch({ type: "SET_IS_LOADING", payload: false });
        }
    };

    // Like a Client change, a filter change drops the shown list first: otherwise, while loading or after a
    // failed request, prices from the previous price type or date would be shown under the new one.
    const reloadWithFilter = (changes) => {
        if (client) {
            setPreview(null);
            fetchPrices(currentFilters(changes), 0);
        }
    };

    const handleCategoryChange = (event, newCategory) => {
        setCategory(newCategory);
        reloadWithFilter({ category: newCategory });
    };

    const handlePriceTypeChange = (event) => {
        const newIsOutlet = event.target.value === "outlet";

        setIsOutlet(newIsOutlet);
        reloadWithFilter({ isOutlet: newIsOutlet });
    };

    const isSameDate = (date, otherDate) => date === otherDate || (date !== null && otherDate !== null && date.isSame(otherDate, "day"));

    const handlePricingDateChange = (date, context) => {
        setPricingDateInput(date);

        // A half-typed date is not one to load prices for: it is either invalid or, while the year is typed
        // digit by digit, a year such as 0002 or 0202 that the field reports as before its minimum date.
        if (context?.validationError || (date !== null && !(moment.isMoment(date) && date.isValid()))) {
            return;
        }

        if (isSameDate(date, pricingDate)) {
            return;
        }

        setPricingDate(date);
        reloadWithFilter({ pricingDate: date });
    };

    const search = () => {
        fetchPrices(currentFilters(), 0);
    };

    const handleSearchTermKeyDown = (event) => {
        if (event.key === KeyConstants.enter()) {
            search();
        }
    };

    const handleChangePage = (event, newPage) => {
        fetchPrices(currentFilters(), newPage);
    };

    // A price of 0 is a price, so only a missing one reads as "No price".
    const formatPrice = (item) => {
        if (item.price === null || item.price === undefined) {
            return props.noPriceLabel;
        }

        return `${Number(item.price).toFixed(2)} ${item.currencyCode}`;
    };

    const renderMessage = (message) => (
        <section className="section is-flex-centered">
            <span className="is-title is-5">{message}</span>
        </section>
    );

    const renderPreview = () => {
        if (!client) {
            return renderMessage(props.selectClientToPreviewPricesLabel);
        }

        if (!preview) {
            return null;
        }

        if (preview.pricesHidden) {
            return renderMessage(props.pricesHiddenForClientLabel);
        }

        if (!preview.items || preview.items.length === 0) {
            return renderMessage(props.noResultsLabel);
        }

        return (
            <div className="table-container">
                <div className="price-preview__table">
                    <TableContainer component={Paper}>
                        <Table aria-label={props.title}>
                            <TableHead>
                                <TableRow>
                                    <TableCell>{props.imageLabel}</TableCell>
                                    <TableCell>{props.nameLabel}</TableCell>
                                    <TableCell>{props.skuLabel}</TableCell>
                                    <TableCell>{props.categoryLabel}</TableCell>
                                    <TableCell>{props.priceLabel}</TableCell>
                                </TableRow>
                            </TableHead>
                            <TableBody>
                                {preview.items.map((item) =>
                                    <TableRow key={item.id}>
                                        <TableCell>
                                            {item.imageUrl &&
                                                <img className="price-preview__image" src={item.imageUrl} alt={item.name} />
                                            }
                                        </TableCell>
                                        <TableCell>{item.name}</TableCell>
                                        <TableCell>{item.sku}</TableCell>
                                        <TableCell>{item.categoryName}</TableCell>
                                        <TableCell>{formatPrice(item)}</TableCell>
                                    </TableRow>
                                )}
                            </TableBody>
                        </Table>
                    </TableContainer>
                </div>
                <div className="price-preview__pagination is-flex-centered">
                    <TablePagination
                        labelDisplayedRows={({ from, to, count }) => `${from} - ${to} ${props.displayedRowsLabel} ${count}`}
                        labelRowsPerPage={props.rowsPerPageLabel}
                        rowsPerPageOptions={[props.defaultItemsPerPage]}
                        component="div"
                        count={preview.total}
                        page={preview.page}
                        onPageChange={handleChangePage}
                        rowsPerPage={props.defaultItemsPerPage}
                    />
                </div>
            </div>
        );
    };

    return (
        <section className="section section-small-padding price-preview">
            <h1 className="subtitle is-4">{props.title}</h1>
            <div className="columns is-desktop">
                <div className="column is-one-quarter-desktop">
                    <Autocomplete
                        options={props.clients}
                        getOptionLabel={(option) => option.name}
                        // Two Clients may share a name, so the id tells the options apart.
                        getOptionKey={(option) => option.id}
                        isOptionEqualToValue={(option, value) => option.id === value.id}
                        id="client"
                        fullWidth={true}
                        value={client}
                        onChange={handleClientChange}
                        renderInput={(params) => <TextField {...params} label={props.clientLabel} placeholder={props.selectClientLabel} variant="standard" />}
                    />
                </div>
                <div className="column is-one-quarter-desktop">
                    <Autocomplete
                        options={props.categories}
                        getOptionLabel={(option) => option.name}
                        getOptionKey={(option) => option.id}
                        isOptionEqualToValue={(option, value) => option.id === value.id}
                        id="category"
                        fullWidth={true}
                        value={category}
                        onChange={handleCategoryChange}
                        disabled={!client}
                        renderInput={(params) => <TextField {...params} label={props.categoryLabel} placeholder={props.allCategoriesLabel} variant="standard" />}
                    />
                </div>
                <div className="column is-one-quarter-desktop">
                    <FormControl fullWidth={true} variant="standard">
                        <InputLabel id="priceType-label">{props.priceTypeLabel}</InputLabel>
                        <Select
                            labelId="priceType-label"
                            id="priceType"
                            name="priceType"
                            value={isOutlet ? "outlet" : "regular"}
                            onChange={handlePriceTypeChange}>
                            <MenuItem value="regular">{props.regularLabel}</MenuItem>
                            <MenuItem value="outlet">{props.outletLabel}</MenuItem>
                        </Select>
                    </FormControl>
                </div>
                <div className="column is-one-quarter-desktop">
                    <LocalizationProvider dateAdapter={AdapterMoment}>
                        <DatePicker
                            label={props.pricingDateLabel}
                            value={pricingDateInput}
                            onChange={handlePricingDateChange}
                            slotProps={{
                                field: { clearable: true },
                                actionBar: { actions: ["clear"] },
                                textField: {
                                    id: "pricingDate",
                                    variant: "standard",
                                    fullWidth: true,
                                    helperText: props.pricingDateHelperText
                                }
                            }} />
                    </LocalizationProvider>
                </div>
            </div>
            <div className="price-preview__search is-flex-centered">
                <TextField
                    id="search"
                    name="search"
                    value={searchTerm}
                    onChange={(event) => setSearchTerm(event.target.value)}
                    onKeyDown={handleSearchTermKeyDown}
                    variant="standard"
                    className="price-preview__search-field"
                    label={props.searchLabel}
                    type="search"
                    autoComplete="off"
                    disabled={!client} />
                <Button onClick={search} type="button" variant="contained" color="primary" disabled={!client}>
                    {props.searchLabel}
                </Button>
            </div>
            {renderPreview()}
            {state.isLoading && <CircularProgress className="progressBar" />}
        </section>
    );
};

PricePreview.propTypes = {
    title: PropTypes.string.isRequired,
    clients: PropTypes.array.isRequired,
    categories: PropTypes.array.isRequired,
    searchApiUrl: PropTypes.string.isRequired,
    defaultItemsPerPage: PropTypes.number.isRequired,
    clientLabel: PropTypes.string.isRequired,
    selectClientLabel: PropTypes.string.isRequired,
    searchLabel: PropTypes.string.isRequired,
    priceTypeLabel: PropTypes.string.isRequired,
    regularLabel: PropTypes.string.isRequired,
    outletLabel: PropTypes.string.isRequired,
    pricingDateLabel: PropTypes.string.isRequired,
    pricingDateHelperText: PropTypes.string.isRequired,
    categoryLabel: PropTypes.string.isRequired,
    allCategoriesLabel: PropTypes.string.isRequired,
    imageLabel: PropTypes.string.isRequired,
    nameLabel: PropTypes.string.isRequired,
    skuLabel: PropTypes.string.isRequired,
    priceLabel: PropTypes.string.isRequired,
    noPriceLabel: PropTypes.string.isRequired,
    selectClientToPreviewPricesLabel: PropTypes.string.isRequired,
    pricesHiddenForClientLabel: PropTypes.string.isRequired,
    noResultsLabel: PropTypes.string.isRequired,
    rowsPerPageLabel: PropTypes.string.isRequired,
    displayedRowsLabel: PropTypes.string.isRequired,
    generalErrorMessage: PropTypes.string.isRequired
};

export default PricePreview;
